using SecsGem.NetCore.Handler;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler
{
    [SecsGemStream(2, 31)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    [SecsGemLane(SecsGemLane.Clock)]
    public class SecsGemServerHandlerS2F31 : SecsGemServerStreamHandler
    {
        public override SecsValue? Busy => B(1); // Not done;

        public override async Task Execute()
        {
            var time = Context.Message.Root.ReadRequiredText();
            var success = await Context.Kernel.CallAsync(x => x.SetTime(time), false);
            await Context.ReplyAsync(B((byte)(success ? 0 : 1)));
        }
    }
}
