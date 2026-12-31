using SecsGem.NetCore.Handler;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler
{
    [SecsGemStream(2, 23)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    [SecsGemLane(SecsGemLane.Trace)]
    public class SecsGemServerHandlerS2F23 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            await Context.ReplyAsync(B((byte)Context.Kernel.Traces.Start(Context.Message.Root)));
        }
    }
}
