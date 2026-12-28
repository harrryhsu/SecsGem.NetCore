using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.Handler.Common;

namespace SecsGem.NetCore.Handler.Server
{
    public class SecsGemServerRequestHandler : SecsGemRequestHandler<SecsGemServer>
    {
        internal override async Task Handle(SecsGemRequestContext<SecsGemServer> context)
        {
            var handler = _handlers.FirstOrDefault(x => x.IsMatch(context.Message.S, context.Message.F));

            if (handler != null)
            {
                if ((int)context.Kernel.State.Current < (int)handler.FunctionType)
                {
                    await context.AbortAsync();
                    return;
                }

                try
                {
                    await Execute(handler, context);

                    if (handler.FunctionType == SecsGemFunctionType.Operation)
                    {
                        context.Kernel.SaveSettings();
                    }

                    if (!context.HasReplied)
                    {
                        await context.Error(HsmsErrorCode.IllegalData);
                        await context.Kernel.Emit(new SecsGemErrorEvent
                        {
                            Message = $"SecsGemStreamHandler {handler.HandlerType} does not reply to the message"
                        });
                    }
                }
                catch (Exception ex)
                {
                    await context.Kernel.Emit(new SecsGemErrorEvent
                    {
                        Message = $"Error while handling request {context.Message}: {ex}",
                    });

                    if (!context.HasReplied)
                    {
                        await context.Error(HsmsErrorCode.IllegalData);
                    }
                }
            }
            else
            {
                await context.Kernel.Emit(new SecsGemServerOrphanMessageEvent
                {
                    Context = context,
                });

                if (!context.HasReplied)
                {
                    await context.Error(_handlers.Any(x => x.Stream == context.Message.S) ? HsmsErrorCode.UnrecognizedFunction : HsmsErrorCode.UnrecognizedStream);
                }
            }
        }
    }
}