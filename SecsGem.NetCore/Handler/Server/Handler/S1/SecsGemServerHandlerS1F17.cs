using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.State.Server;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 17)]
    [SecsGemFunctionType(SecsGemFunctionType.Communication)]
    public class SecsGemServerHandlerS1F17 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            byte res;
            if (Context.Kernel.State.IsReadable)
            {
                res = 2; // Already online
            }
            else
            {
                res = (byte)(await Context.Kernel.State.TriggerAsync(GemServerStateTrigger.GoOnline, false) ? 0 : 1);
            }

            await Context.ReplyAsync(B(res));
        }
    }
}