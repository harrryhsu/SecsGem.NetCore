using SecsGem.NetCore.Handler.Common;

namespace SecsGem.NetCore.Handler.Server
{
    public class SecsGemServerRequestHandler : SecsGemRequestHandler<SecsGemServer, ISecsGemEquipment>
    {
        private protected override bool IsAllowed(SecsGemServer kernel, SecsGemFunctionType type) => (int)kernel.State.Current >= (int)type;

        private protected override void OnHandled(SecsGemServer kernel, SecsGemFunctionType type)
        {
            if (type == SecsGemFunctionType.Operation) kernel.SaveSettings();
        }
    }
}
