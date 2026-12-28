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
            else if (Context.Kernel.State.OperatorOffline || !Context.Kernel.State.IsExact(GemServerStateModel.ControlOffLine))
            {
                res = 1; // The operator took it offline
            }
            else
            {
                var trigger = Context.Kernel.State.OnlineLocal ? GemServerStateTrigger.GoOnlineLocal : GemServerStateTrigger.GoOnlineRemote;
                var changed = await Context.Kernel.State.TriggerAsync(trigger);
                // The operator may have been faster
                res = (byte)(!Context.Kernel.State.IsReadable ? 1 : changed ? 0 : 2);
            }

            await Context.ReplyAsync(B(res));
        }
    }
}