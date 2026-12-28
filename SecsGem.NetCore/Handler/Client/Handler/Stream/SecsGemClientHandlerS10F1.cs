using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Feature.Common;
using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Client
{
    [SecsGemStream(10, 1)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemClientHandlerS10F1 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            var id = Context.Message.SecsItem[0].FirstValue<byte>();
            var text = Context.Message.SecsItem[1].ToText();

            var display = new TerminalText { Id = id, Lines = new[] { text } };
            var result = await Context.Kernel.CallAsync(x => x.DisplayText(display), SECS_RESPONSE.ACKC10.WillNotBeDisplayed);
            await Context.ReplyAsync(B((byte)result));
        }
    }
}