using SecsGem.NetCore.Error;

namespace SecsGem.NetCore.State.Server
{
    public class GemServerStateMachine : GemStateMachine<GemServerStateModel, GemServerStateTrigger>
    {
        private readonly SecsGemServer _kernel;

        /// <summary>
        /// What the operator selected last: ControlEquipmentOffLine, ControlOnlineLocal or ControlOnlineRemote. Holds across
        /// connections, the host can only move between ControlOffLine and this one.
        /// </summary>
        internal GemServerStateModel Choice { get; private set; }

        internal bool OnlineLocal => Choice == GemServerStateModel.ControlOnlineLocal;

        internal bool OperatorOffline => Choice == GemServerStateModel.ControlEquipmentOffLine;

        public bool IsOperable => IsExact(GemServerStateModel.ControlOnlineRemote);

        public bool IsReadable => IsMoreThan(GemServerStateModel.ControlOnlineLocal);

        internal GemServerStateMachine(SecsGemServer kernel) : base(GemServerStateModel.Disconnected)
        {
            _kernel = kernel;
            Choice = kernel._option.InitialControlState is GemServerStateModel.ControlOnlineLocal or GemServerStateModel.ControlEquipmentOffLine
                ? kernel._option.InitialControlState
                : GemServerStateModel.ControlOnlineRemote;

            _state.Configure(GemServerStateModel.Disconnected)
                .Permit(GemServerStateTrigger.Connect, GemServerStateModel.Connected);

            _state.Configure(GemServerStateModel.Connected)
                .Permit(GemServerStateTrigger.Select, GemServerStateModel.Selected)
                .Permit(GemServerStateTrigger.Disconnect, GemServerStateModel.Disconnected);

            _state.Configure(GemServerStateModel.Selected)
                .Permit(GemServerStateTrigger.EstablishCommunication, GemServerStateModel.ControlOffLine)
                .Permit(GemServerStateTrigger.Disconnect, GemServerStateModel.Disconnected);

            _state.Configure(GemServerStateModel.ControlEquipmentOffLine)
                .Permit(GemServerStateTrigger.GoOnlineLocal, GemServerStateModel.ControlOnlineLocal)
                .Permit(GemServerStateTrigger.GoOnlineRemote, GemServerStateModel.ControlOnlineRemote)
                .Permit(GemServerStateTrigger.Disconnect, GemServerStateModel.Disconnected);

            _state.Configure(GemServerStateModel.ControlOffLine)
                .Permit(GemServerStateTrigger.GoEquipmentOffline, GemServerStateModel.ControlEquipmentOffLine)
                .Permit(GemServerStateTrigger.GoOnlineLocal, GemServerStateModel.ControlOnlineLocal)
                .Permit(GemServerStateTrigger.GoOnlineRemote, GemServerStateModel.ControlOnlineRemote)
                .Permit(GemServerStateTrigger.Disconnect, GemServerStateModel.Disconnected);

            _state.Configure(GemServerStateModel.ControlOnlineRemote)
                .Permit(GemServerStateTrigger.GoOffline, GemServerStateModel.ControlOffLine)
                .Permit(GemServerStateTrigger.GoEquipmentOffline, GemServerStateModel.ControlEquipmentOffLine)
                .Permit(GemServerStateTrigger.GoOnlineLocal, GemServerStateModel.ControlOnlineLocal)
                .Permit(GemServerStateTrigger.Disconnect, GemServerStateModel.Disconnected);

            _state.Configure(GemServerStateModel.ControlOnlineLocal)
                .Permit(GemServerStateTrigger.GoOffline, GemServerStateModel.ControlOffLine)
                .Permit(GemServerStateTrigger.GoEquipmentOffline, GemServerStateModel.ControlEquipmentOffLine)
                .Permit(GemServerStateTrigger.GoOnlineRemote, GemServerStateModel.ControlOnlineRemote)
                .Permit(GemServerStateTrigger.Disconnect, GemServerStateModel.Disconnected);
        }

        internal Task Choose(GemServerStateModel choice)
        {
            return _change.ExecuteAsync(() =>
            {
                Choice = choice;
                return Task.CompletedTask;
            });
        }

        /// <summary>
        /// The operator may have selected something else meanwhile
        /// </summary>
        private protected override bool IsWanted(GemServerStateTrigger trigger) => trigger switch
        {
            GemServerStateTrigger.GoEquipmentOffline => Choice == GemServerStateModel.ControlEquipmentOffLine,
            GemServerStateTrigger.GoOnlineLocal => Choice == GemServerStateModel.ControlOnlineLocal,
            GemServerStateTrigger.GoOnlineRemote => Choice == GemServerStateModel.ControlOnlineRemote,
            _ => true
        };

        /// <summary>
        /// Both sides send S1F13 at the same time, whichever is answered first establishes communication
        /// </summary>
        private protected override bool IsDone(GemServerStateTrigger trigger)
            => trigger == GemServerStateTrigger.EstablishCommunication && IsMoreThan(GemServerStateModel.ControlEquipmentOffLine);

        private protected override Task OnChanged(GemServerStateModel from, GemServerStateModel to) => _kernel.OnStateChanged(from, to);

        private protected override Task ReportAsync(SecsGemException error) => _kernel.ReportAsync(error);
    }
}
