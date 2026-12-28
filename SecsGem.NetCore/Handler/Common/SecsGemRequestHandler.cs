using SecsGem.NetCore.Error;
using System.Reflection;

namespace SecsGem.NetCore.Handler.Common
{
    public abstract class SecsGemRequestHandler<TKernal>
    {
        protected readonly List<SecsGemStreamHandlerCache> _handlers = new();

        public SecsGemRequestHandler()
        {
            Assembly.GetExecutingAssembly()
                .GetTypes()
                .Where(x => x.IsAssignableTo(typeof(SecsGemStreamHandler<TKernal>)) && !x.IsAbstract && !x.IsInterface)
                .ToList()
                .ForEach(x =>
                {
                    Register(x);
                });
        }

        public void Register<THandler>() where THandler : SecsGemStreamHandler<TKernal>
        {
            var type = typeof(THandler);
            Register(type);
        }

        public void Register(Type type)
        {
            if (!type.IsAssignableTo(typeof(SecsGemStreamHandler<TKernal>))) throw new SecsGemException($"[{type}] is not assignable to ISecsGemStreamHandler");
            var functionAttr = type.GetCustomAttribute<SecsGemFunctionTypeAttribute>();
            var streamAttr = type.GetCustomAttribute<SecsGemStreamAttribute>();
            if (functionAttr == null || streamAttr == null)
            {
                throw new SecsGemException($"[{type}] Missing attribute");
            }

            _handlers.RemoveAll(x => x.IsMatch(streamAttr.Stream, streamAttr.Function));
            _handlers.Add(new SecsGemStreamHandlerCache
            {
                HandlerType = type,
                FunctionType = functionAttr.Type,
                Stream = streamAttr.Stream,
                Function = streamAttr.Function,
            });
        }

        internal abstract Task Handle(SecsGemRequestContext<TKernal> context);

        protected static async Task Execute(SecsGemStreamHandlerCache handler, SecsGemRequestContext<TKernal> context)
        {
            var executor = Activator.CreateInstance(handler.HandlerType) as SecsGemStreamHandler<TKernal>;
            executor.Context = context;
            await executor.Execute();
        }
    }
}