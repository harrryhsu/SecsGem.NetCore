using SecsGem.NetCore.Feature.Common;
using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(10, 9)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    [SecsGemLane(SecsGemLane.Terminal)]
    public class SecsGemServerHandlerS10F9 : SecsGemServerStreamHandler
    {
        public override SecsValue? Busy => B((byte)SECS_RESPONSE.ACKC10.WillNotBeDisplayed);

        public override async Task Execute()
        {
            var text = Context.Message.Root[0].ReadText();

            var display = new TerminalText { IsBroadcast = true, Lines = new[] { text } };
            var result = await Context.Kernel.CallAsync(x => x.DisplayText(display), SECS_RESPONSE.ACKC10.WillNotBeDisplayed);
            await Context.ReplyAsync(B((byte)result));
        }
    }
}