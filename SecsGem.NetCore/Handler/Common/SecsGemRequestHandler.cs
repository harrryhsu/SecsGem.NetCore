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
            if (handler == null)
            {
                await HandleUnknown(context);
                return;
            }

            if (!IsAllowed(context.Kernel, handler.FunctionType))
            {
                await context.AbortAsync();
                return;
            }

            try
            {
                var instance = (SecsGemStreamHandler<TKernel>)Activator.CreateInstance(handler.HandlerType);
                instance.Context = context;
                await instance.Execute();
                OnHandled(context.Kernel, handler.FunctionType);
                if (!context.HasReplied) throw new SecsGemException($"{handler.HandlerType} does not reply to the message");
            }
            catch (Exception ex)
            {
                await context.Kernel.ReportAsync(new SecsGemException($"Error while handling request {context.Message}", ex));
                if (!context.HasReplied) await context.Error(HsmsErrorCode.IllegalData);
            }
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
