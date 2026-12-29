using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 15)]
    [SecsGemFunctionType(SecsGemFunctionType.Communication)]
    public class SecsGemServerHandlerS1F15 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            await Context.Kernel.State.HostOffline();
            await Context.ReplyAsync(B(0x0));
        }
    }
}