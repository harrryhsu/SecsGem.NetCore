using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.State.Server;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 13)]
    [SecsGemFunctionType(SecsGemFunctionType.Communication)]
    public class SecsGemServerHandlerS1F13 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            // Allowed at any time, already communicating is a success
            var success = Context.Kernel.State.IsMoreThan(GemServerStateModel.ControlEquipmentOffLine)
                || await Context.Kernel.State.TriggerAsync(GemServerStateTrigger.EstablishCommunication, false);
            var res = (byte)(success ? 0 : 1);

            await Context.ReplyAsync(L(
                B(res),
                L(
                    A(Context.Kernel.Feature.Device.Model),
                    A(Context.Kernel.Feature.Device.Revision)
                )
            ));
        }
    }
}