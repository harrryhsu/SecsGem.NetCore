using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Handler.Common;

namespace SecsGem.NetCore.Handler.Client
{
    public class SecsGemClientRequestHandler : SecsGemRequestHandler<SecsGemClient>
    {
        internal override async Task Handle(SecsGemRequestContext<SecsGemClient> context)
        {
            var handler = _handlers.FirstOrDefault(x => x.IsMatch(context.Message.S, context.Message.F));

            if (handler != null)
            {
                try
                {
                    await Execute(handler, context);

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
                await context.Kernel.Emit(new SecsGemClientOrphanMessageEvent
                {
                    Context = context,
                });

                if (!context.HasReplied)
                {
                    await context.Error(HsmsErrorCode.UnrecognizedFunction);
                }
            }
        }
    }
}