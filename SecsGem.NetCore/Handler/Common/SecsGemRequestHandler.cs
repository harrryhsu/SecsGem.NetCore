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
        /// Replies that are still to come. The other side decides how much it sends without waiting, at the limit the next message waits.
        /// </summary>
        private readonly SemaphoreSlim _later = new(100);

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
                    context.BeforeReply = () => OnHandled(context.Kernel, handler.FunctionType);
                    await instance.Execute();
                    if (context.Later == null) Finish(context, handler);
                }
            });
            // Failed after ReplyLater, that is already answered
            if (context.Later == null || context.HasReplied) return;

            if (!_later.Wait(0))
            {
                await _later.WaitAsync();
                // The operator may have taken control meanwhile
                if (handler != null && !IsAllowed(context.Kernel, handler.FunctionType))
                {
                    _later.Release();
                    await Answer(context, context.AbortAsync);
                    return;
                }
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
                    // Same as in Handle, it was waiting for its turn
                    if (context.Turn != null && !IsAllowed(context.Kernel, handler.FunctionType))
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
                _later.Release();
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

        private void Finish(SecsGemRequestContext<TKernel> context, SecsGemStreamHandlerCache handler)
        {
            // Again, a handler may change something after its reply
            if (handler != null) OnHandled(context.Kernel, handler.FunctionType);
            if (!context.HasReplied) throw new SecsGemException($"{handler?.HandlerType} does not reply to the message");
        }

        private async Task HandleUnknown(SecsGemRequestContext<TKernel> context)
        {
            var reply = await context.Kernel.CallAsync(x => x.UnknownMessage(context.Message), (SecsMessage)null);
            if (reply != null) await context.ReplyAsync(reply);
            else await context.Error(_handlers.Any(x => x.Stream == context.Message.S) ? HsmsErrorCode.UnrecognizedFunction : HsmsErrorCode.UnrecognizedStream);
        }

        private protected virtual bool IsAllowed(TKernel kernel, SecsGemFunctionType type) => true;

        private protected virtual void OnHandled(TKernel kernel, SecsGemFunctionType type)
        { }
    }
}
