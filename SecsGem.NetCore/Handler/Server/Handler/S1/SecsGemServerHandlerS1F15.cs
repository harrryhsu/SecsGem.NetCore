using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.State.Server;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 15)]
    [SecsGemFunctionType(SecsGemFunctionType.Communication)]
    public class SecsGemServerHandlerS1F15 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            if (Context.Kernel.State.IsReadable)
            {
                await Context.Kernel.State.TriggerAsync(GemServerStateTrigger.GoOffline, true);
            }
            await Context.ReplyAsync(B(0x0));
        }
    }
}