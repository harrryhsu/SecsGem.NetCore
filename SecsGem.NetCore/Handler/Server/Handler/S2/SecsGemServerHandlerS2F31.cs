using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 31)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    [SecsGemLane(SecsGemLane.Clock)]
    public class SecsGemServerHandlerS2F31 : SecsGemServerStreamHandler
    {
        public override SecsValue? Busy => B(1); // Not done;

        public override async Task Execute()
        {
            var time = Context.Message.Root.ReadText();
            var success = await Context.Kernel.CallAsync(x => x.SetTime(time), false);
            await Context.ReplyAsync(B((byte)(success ? 0 : 1)));
        }
    }
}
