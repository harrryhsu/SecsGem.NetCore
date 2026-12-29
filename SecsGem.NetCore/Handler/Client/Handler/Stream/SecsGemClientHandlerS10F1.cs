using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Feature.Common;
using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Client
{
    [SecsGemStream(10, 1)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemClientHandlerS10F1 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            var id = Context.Message.Root[0].ToByte();
            var text = Context.Message.Root[1].ReadText();

            var display = new TerminalText { Id = id, Lines = new[] { text } };
            var result = await Context.Kernel.CallAsync(x => x.DisplayText(display), SECS_RESPONSE.ACKC10.WillNotBeDisplayed);
            await Context.ReplyAsync(B((byte)result));
        }
    }
}