using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.State.Server;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 1)]
    [SecsGemFunctionType(SecsGemFunctionType.Communication)]
    public class SecsGemServerHandlerS1F1 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            if (Context.Kernel.State.IsMoreThan(GemServerStateModel.ControlOnlineLocal))
            {
                await Context.ReplyAsync(L(
                    A(Context.Kernel.Feature.Device.Model),
                    A(Context.Kernel.Feature.Device.Revision)
                ));
            }
            else
            {
                await Context.AbortAsync();
            }
        }
    }
}