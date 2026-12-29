using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Error;
using System.Reflection;
using System.Threading.Channels;

namespace SecsGem.NetCore.Handler.Common
{
    /// <summary>
    /// Finds the handler of a message and makes sure the other side gets an answer
    /// </summary>
    public abstract class SecsGemRequestHandler<TKernel, THandler>
        where TKernel : SecsGemPeer<THandler>
        where THandler : class, ISecsGemHandler
    {
        private readonly List<SecsGemStreamHandlerCache> _handlers = new();

        /// <summary>
        /// Handlers running or waiting for their lane, see SecsGemOption.MaxRunningHandlers
        /// </summary>
        private int _running;

        /// <summary>
        /// Lanes that run one after the other, Line and Parallel have none.
        /// Line only queues work here and never waits for a lane, so a lane may wait for Line (S7F3) and then FeatureStore.
        /// </summary>
        private readonly Dictionary<SecsGemLane, SerialLane> _lanes = new()
        {
            [SecsGemLane.Constants] = new(),
            [SecsGemLane.Terminal] = new(),
            [SecsGemLane.Clock] = new(),
            [SecsGemLane.ProcessPrograms] = new(),
        };

        /// <summary>
        /// Runs its work one at a time in the order it was queued
        /// </summary>
        private sealed class SerialLane
        {
            // Unbounded, MaxRunningHandlers already limits what can be in it
            private readonly Channel<Func<Task>> _queue = Channel.CreateUnbounded<Func<Task>>(new() { SingleReader = true });

            public SerialLane() => _ = Task.Run(Read);

            public void Enqueue(Func<Task> work) => _queue.Writer.TryWrite(work);

            /// <summary>
            /// The work never throws, RunLater answers and reports for it
            /// </summary>
            private async Task Read()
            {
                await foreach (var work in _queue.Reader.ReadAllAsync()) await work();
            }
        }

        private protected SecsGemRequestHandler()
        {
            foreach (var x in Assembly.GetExecutingAssembly().GetTypes())
            {
                if (x.IsAssignableTo(typeof(SecsGemStreamHandler<TKernel>)) && !x.IsAbstract) Register(x);
            }
        }

        /// <summary>
        /// Add a handler for a message, or replace the existing one
        /// </summary>
        public void Register<T>() where T : SecsGemStreamHandler<TKernel> => Register(typeof(T));

        public void Register(Type type)
        {
            if (!type.IsAssignableTo(typeof(SecsGemStreamHandler<TKernel>))) throw new SecsGemException($"[{type}] is not a {typeof(SecsGemStreamHandler<TKernel>)}");
            var functionAttr = type.GetCustomAttribute<SecsGemFunctionTypeAttribute>();
            var streamAttr = type.GetCustomAttribute<SecsGemStreamAttribute>();
            if (functionAttr == null || streamAttr == null) throw new SecsGemException($"[{type}] Missing attribute");

            _handlers.RemoveAll(x => x.IsMatch(streamAttr.Stream, streamAttr.Function));
            _handlers.Add(new SecsGemStreamHandlerCache
            {
                HandlerType = type,
                FunctionType = functionAttr.Type,
                Lane = type.GetCustomAttribute<SecsGemLaneAttribute>()?.Lane ?? SecsGemLane.Line,
                Stream = streamAttr.Stream,
                Function = streamAttr.Function,
            });
        }

        internal async Task Handle(SecsGemRequestContext<TKernel> context)
        {
            if (context.Malformed != null)
            {
                await Answer(context, () => throw context.Malformed);
                return;
            }

            var handler = _handlers.FirstOrDefault(x => x.IsMatch(context.Message.S, context.Message.F));
            if (handler != null && !IsAllowed(context.Kernel, handler.FunctionType))
            {
                await Answer(context, context.AbortAsync);
                return;
            }

            var instance = handler == null ? null : (SecsGemStreamHandler<TKernel>)Activator.CreateInstance(handler.HandlerType);
            if (instance != null) instance.Context = context;

            // A message without a handler asks the code of the user, so it is not in line
            var lane = handler?.Lane ?? SecsGemLane.Parallel;

            // In line it can not pile up, so the host can still check the equipment and go online when the rest is full
            if (lane == SecsGemLane.Line && handler.FunctionType == SecsGemFunctionType.Communication)
            {
                await Run(context, handler, instance);
                return;
            }

            // Never waits here: the next message and the end of the connection come after this one
            if (Interlocked.Increment(ref _running) > context.Kernel._option.MaxRunningHandlers)
            {
                Interlocked.Decrement(ref _running);
                await Answer(context, () => instance?.Busy == null ? context.AbortAsync() : context.ReplyAsync(instance.Busy));
                return;
            }

            if (lane == SecsGemLane.Line)
            {
                try
                {
                    await Run(context, handler, instance);
                }
                finally
                {
                    Interlocked.Decrement(ref _running);
                }
                return;
            }

            // Queued here to keep the order of the messages, but nobody waits for it here
            if (_lanes.TryGetValue(lane, out var serial)) serial.Enqueue(() => RunLater(context, handler, instance));
            else _ = RunLater(context, handler, instance);
        }

        /// <summary>
        /// Never throws and never runs on the thread of the caller, the code of the user may block it
        /// </summary>
        private Task RunLater(SecsGemRequestContext<TKernel> context, SecsGemStreamHandlerCache handler, SecsGemStreamHandler<TKernel> instance) => Task.Run(async () =>
        {
            try
            {
                // Nobody waits for it anymore, and a new session must not be surprised by it
                if (context.IsClosed) return;

                // The operator may have taken control while it was waiting for its lane or a thread
                if (handler != null && !IsAllowed(context.Kernel, handler.FunctionType))
                {
                    await Answer(context, context.AbortAsync);
                    return;
                }
                await Run(context, handler, instance);
            }
            finally
            {
                Interlocked.Decrement(ref _running);
            }
        });

        private Task Run(SecsGemRequestContext<TKernel> context, SecsGemStreamHandlerCache handler, SecsGemStreamHandler<TKernel> instance) => Answer(context, async () =>
        {
            if (instance == null) await HandleUnknown(context);
            else await instance.Execute();
            Finish(context, handler);
        });

        /// <summary>
        /// Never throws, the other side gets an error if the action does
        /// </summary>
        private static async Task Answer(SecsGemRequestContext<TKernel> context, Func<Task> action)
        {
            try
            {
                await action();
            }
            catch (Exception ex)
            {
                // Only stream and function, the items are gone after the reply
                await context.Kernel.ReportAsync(new SecsGemException($"Error while handling request S{context.Message.S}F{context.Message.F}", ex));
                try
                {
                    if (!context.HasReplied) await context.Error(HsmsErrorCode.IllegalData);
                }
                catch (Exception error)
                {
                    await context.Kernel.ReportAsync(new SecsGemException("Error not sent", error));
                }
            }
        }

        private static void Finish(SecsGemRequestContext<TKernel> context, SecsGemStreamHandlerCache handler)
        {
            if (!context.HasReplied) throw new SecsGemException($"{handler?.HandlerType} does not reply to the message");
        }

        private async Task HandleUnknown(SecsGemRequestContext<TKernel> context)
        {
            var reply = await context.Kernel.CallAsync(x => x.UnknownMessage(context.Message), (SecsMessage)null);
            if (reply != null) await context.SendReplyAsync(reply);
            else await context.Error(_handlers.Any(x => x.Stream == context.Message.S) ? HsmsErrorCode.UnrecognizedFunction : HsmsErrorCode.UnrecognizedStream);
        }

        private protected virtual bool IsAllowed(TKernel kernel, SecsGemFunctionType type) => true;
    }
}
