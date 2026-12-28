using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Event.Client;
using SecsGem.NetCore.Handler.Common;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(5, 9)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemClientHandlerS5F9 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            await Context.Kernel.Emit(new SecsGemNotifyExceptionEvent
            {
                Timestamp = Context.Message.SecsItem[0].ToText(),
                Id = Context.Message.SecsItem[1].ToText(),
                Type = Context.Message.SecsItem[2].ToText(),
                Message = Context.Message.SecsItem[3].ToText(),
                RecoveryMessage = string.Join("", Context.Message.SecsItem[4].Items.Select(x => x.ToText())),
            });

            await Context.ReplyAsync();
        }
    }
}