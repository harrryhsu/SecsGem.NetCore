using SecsGem.NetCore.Handler;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler
{
    [SecsGemStream(10, 9)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    [SecsGemLane(SecsGemLane.Terminal)]
    public class SecsGemServerHandlerS10F9 : SecsGemServerStreamHandler
    {
        public override SecsValue? Busy => B((byte)SecsAck.ACKC10.WillNotBeDisplayed);

        public override async Task Execute()
        {
            var text = Context.Message.Root.ReadRequiredText();

            var display = new TerminalText { IsBroadcast = true, Lines = new[] { text } };
            var result = await Context.Kernel.CallAsync(x => x.DisplayText(display), SecsAck.ACKC10.WillNotBeDisplayed);
            await Context.ReplyAsync(B((byte)result));
        }
    }
}
