using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.State.Server;

namespace SecsGem.NetCore.Handler.Server
{
    public class SecsGemServerRequestHandler : SecsGemRequestHandler<SecsGemServer, ISecsGemEquipment>
    {
        private protected override bool IsAllowed(SecsGemServer kernel, SecsGemFunctionType type) => type switch
        {
            SecsGemFunctionType.Communication => kernel.State.IsMoreThan(GemServerStateModel.Selected),
            SecsGemFunctionType.Operation => kernel.State.IsOperable,
            _ => kernel.State.IsReadable
        };

        private protected override void OnHandled(SecsGemServer kernel, SecsGemFunctionType type)
        {
            if (type is SecsGemFunctionType.Configuration or SecsGemFunctionType.Operation) kernel.SaveSettings();
        }
    }
}
