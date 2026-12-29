using SecsGem.NetCore.Feature.Common;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(10, 9)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    public class SecsGemServerHandlerS10F9 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var text = Context.Message.SecsItem[0].ToText();

            var display = new TerminalText { IsBroadcast = true, Lines = new[] { text } };
            Context.ReplyLater(Context.Kernel.TerminalTurn, async () =>
            {
                var result = await Context.Kernel.CallAsync(x => x.DisplayText(display), SECS_RESPONSE.ACKC10.WillNotBeDisplayed);
                await Context.ReplyAsync(B((byte)result));
            }, B((byte)SECS_RESPONSE.ACKC10.WillNotBeDisplayed));
        }
    }
}