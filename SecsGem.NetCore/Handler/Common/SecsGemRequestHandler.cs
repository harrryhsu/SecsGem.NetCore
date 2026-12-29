using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using System.Reflection;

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
        /// Replies still to come of all connections. A host that connects again starts its own count, what it left running still counts here.
        /// </summary>
        internal const int MaxRunningReplies = 64;

        private int _running;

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
                Stream = streamAttr.Stream,
                Function = streamAttr.Function,
            });
        }

        internal async Task Handle(SecsGemRequestContext<TKernel> context)
        {
            var handler = _handlers.FirstOrDefault(x => x.IsMatch(context.Message.S, context.Message.F));
            await Answer(context, async () =>
            {
                if (handler == null)
                {
                    context.ReplyLater(() => HandleUnknown(context));
                }
                else if (!IsAllowed(context.Kernel, handler.FunctionType))
                {
                    await context.AbortAsync();
                }
                else
                {
                    var instance = (SecsGemStreamHandler<TKernel>)Activator.CreateInstance(handler.HandlerType);
                    instance.Context = context;
                    await instance.Execute();
                    if (context.Later == null) Finish(context, handler);
                }
            });
            // Failed after ReplyLater, that is already answered
            if (context.Later == null || context.HasReplied) return;

            // Never waits here: the next message, the link test and the end of the connection come after this one
            if (!context.TryStartReply())
            {
                await Answer(context, context.RefuseAsync);
                return;
            }
            if (Interlocked.Increment(ref _running) > MaxRunningReplies)
            {
                Interlocked.Decrement(ref _running);
                context.EndReply();
                await Answer(context, context.RefuseAsync);
                return;
            }
            // Queued here to keep the order of the messages, but nobody waits for it here
            _ = context.Turn == null ? RunLater(context, handler) : context.Turn.ExecuteAsync(() => RunLater(context, handler));
        }

        /// <summary>
        /// Never throws and never runs on the thread of the caller, the code of the user may block it
        /// </summary>
        private Task RunLater(SecsGemRequestContext<TKernel> context, SecsGemStreamHandlerCache handler) => Task.Run(async () =>
        {
            try
            {
                // Nobody waits for it anymore, and a new session must not be surprised by it
                if (context.IsClosed) return;

                await Answer(context, async () =>
                {
                    // The operator may have taken control while it was waiting for a place, its turn or a thread
                    if (handler != null && !IsAllowed(context.Kernel, handler.FunctionType))
                    {
                        await context.AbortAsync();
                        return;
                    }

                    await context.Later();
                    Finish(context, handler);
                });
            }
            finally
            {
                Interlocked.Decrement(ref _running);
                context.EndReply();
            }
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
                catch (SecsGemException) { } // Already reported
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
            if (reply != null) await context.ReplyAsync(reply);
            else await context.Error(_handlers.Any(x => x.Stream == context.Message.S) ? HsmsErrorCode.UnrecognizedFunction : HsmsErrorCode.UnrecognizedStream);
        }

        private protected virtual bool IsAllowed(TKernel kernel, SecsGemFunctionType type) => true;
    }
}
