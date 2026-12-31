using SecsGem.NetCore.Handler;

namespace SecsGem.NetCore.Handler
{
    public class SecsGemServerRequestHandler : SecsGemRequestHandler<SecsGemServer, ISecsGemEquipment>
    {
        public SecsGemServerRequestHandler(SecsGemServer kernel) : base(kernel)
        { }

        private protected override bool IsAllowed(SecsGemServer kernel, SecsGemFunctionType type) => type switch
        {
            SecsGemFunctionType.Communication => kernel.State.Connection >= GemConnectionState.Selected,
            SecsGemFunctionType.Operation => kernel.State.CanOperate,
            _ => kernel.State.IsOnline
        };
    }
}
