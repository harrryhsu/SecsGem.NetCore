using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.State.Client;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Client
{
    [SecsGemStream(1, 13)]
    [SecsGemFunctionType(SecsGemFunctionType.Communication)]
    public class SecsGemClientHandlerS1F13 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            Context.Kernel.Device.Set(Context.Message.SecsItem);
            // Allowed at any time, already communicating is a success
            await Context.Kernel.State.TriggerAsync(GemClientStateTrigger.EstablishCommunication);
            var res = (byte)(Context.Kernel.State.IsMoreThan(GemClientStateModel.ControlOffLine) ? 0 : 1);

            await Context.ReplyAsync(L(
                B(res),
                L()
            ));
        }
    }
}