using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(10, 9)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS10F9 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var text = Context.Message.SecsItem[0].ToText();

            var arg = await Context.Kernel.Emit(new SecsGemTerminalDisplayEvent
            {
                Texts = new List<string> { text },
                IsBroadcast = true
            });

            await Context.ReplyAsync(B((byte)(arg.Failed ? SECS_RESPONSE.ACKC10.WillNotBeDisplayed : arg.Return)));
        }
    }
}