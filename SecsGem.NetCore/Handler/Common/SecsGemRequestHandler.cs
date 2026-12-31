using System.Reflection;
using System.Threading.Channels;

namespace SecsGem.NetCore.Handler
{
    /// <summary>
    /// Finds the handler of a message and makes sure the other side gets an answer
    /// </summary>
    public abstract class SecsGemRequestHandler<TKernel, THandler> : IDisposable
        where TKernel : SecsGemPeer<THandler>
        where THandler : class, ISecsGemHandler
    {
        private readonly List<SecsGemStreamHandlerCache> _handlers = new();

        /// <summary>
        /// Handlers running or waiting for their lane, see SecsGemOption.MaxRunningHandlers
        /// </summary>
        private int _running;

        private readonly CancellationTokenSource _cts = new();

        /// <summary>
        /// Lanes that run one after the other, created when a message for that lane arrives
        /// </summary>
        private readonly Dictionary<string, Lane> _lanes = new();

        /// <summary>
        /// Shared channel for handlers without a lane, workers scale up to MaxRunningHandlers
        /// </summary>
        private readonly Lane _parallel;

        /// <summary>
        /// Runs queued work with up to maxWorkers concurrent readers, started lazily
        /// </summary>
        private sealed class Lane
        {
            // Unbounded, MaxRunningHandlers already limits what can be in it
            private readonly Channel<Func<Task>> _queue;

            private readonly int _maxWorkers;

            private readonly CancellationToken _ct;

            private int _workers;

            public Lane(int maxWorkers, CancellationToken ct)
            {
                _maxWorkers = maxWorkers;
                _ct = ct;
                _queue = Channel.CreateUnbounded<Func<Task>>(new() { SingleReader = maxWorkers == 1 });
            }

            public void Enqueue(Func<Task> work)
            {
                _queue.Writer.TryWrite(work);
                while (true)
                {
                    var current = Volatile.Read(ref _workers);
                    if (current >= _maxWorkers) return;
                    if (Interlocked.CompareExchange(ref _workers, current + 1, current) == current)
                    {
                        _ = Task.Run(Read);
                        return;
                    }
                }
            }

            /// <summary>
            /// The work never throws, RunLater answers and reports for it
            /// </summary>
            private async Task Read()
            {
                try
                {
                    await foreach (var work in _queue.Reader.ReadAllAsync(_ct)) await work();
                }
                catch (OperationCanceledException)
                { }
            }
        }

        private protected SecsGemRequestHandler(TKernel kernel)
        {
            _parallel = new Lane(kernel._option.MaxRunningHandlers, _cts.Token);
            foreach (var x in Assembly.GetExecutingAssembly().GetTypes())
            {
                if (x.IsAssignableTo(typeof(SecsGemStreamHandler<TKernel>)) && !x.IsAbstract) Register(x);
            }
        }

        public void Dispose() => _cts.Cancel();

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
                Lane = type.GetCustomAttribute<SecsGemLaneAttribute>()?.Lane,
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

            var lane = handler?.Lane;

            // Never waits here: the next message and the end of the connection come after this one
            if (Interlocked.Increment(ref _running) > context.Kernel._option.MaxRunningHandlers)
            {
                Interlocked.Decrement(ref _running);
                await Answer(context, () => instance?.Busy == null ? context.AbortAsync() : context.ReplyAsync(instance.Busy));
                return;
            }

            // Queued here to keep the order of the messages, but nobody waits for it here
            var target = string.IsNullOrEmpty(lane) ? _parallel : GetLane(lane);
            target.Enqueue(() => RunLater(context, handler, instance));
        }

        private Lane GetLane(string name)
        {
            lock (_lanes)
            {
                if (!_lanes.TryGetValue(name, out var lane))
                {
                    lane = new Lane(1, _cts.Token);
                    _lanes[name] = lane;
                }
                return lane;
            }
        }

        /// <summary>
        /// Never throws, runs on the lane or shared parallel channel worker
        /// </summary>
        private async Task RunLater(SecsGemRequestContext<TKernel> context, SecsGemStreamHandlerCache handler, SecsGemStreamHandler<TKernel> instance)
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
        }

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
