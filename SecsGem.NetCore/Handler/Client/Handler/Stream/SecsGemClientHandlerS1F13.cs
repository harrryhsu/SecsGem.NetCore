using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.State.Client;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 13)]
    [SecsGemFunctionType(SecsGemFunctionType.Communication)]
    public class SecsGemClientHandlerS1F13 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            var success = await Context.Kernel.State.TriggerAsync(GemClientStateTrigger.EstablishCommunication, false);
            var res = (byte)(success ? 0 : 1);

            await Context.ReplyAsync(L(
                B(res)
            ));
        }
    }
}