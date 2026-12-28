using SecsGem.NetCore.Error;

namespace SecsGem.NetCore.State.Client
{
    public class GemClientStateMachine : GemStateMachine<GemClientStateModel, GemClientStateTrigger>
    {
        private readonly SecsGemClient _kernel;

        internal GemClientStateMachine(SecsGemClient kernel) : base(GemClientStateModel.Disconnected)
        {
            _kernel = kernel;

            _state.Configure(GemClientStateModel.Disconnected)
                .Permit(GemClientStateTrigger.Connect, GemClientStateModel.Connected);

            _state.Configure(GemClientStateModel.Connected)
                .Permit(GemClientStateTrigger.Select, GemClientStateModel.Selected)
                .Permit(GemClientStateTrigger.Disconnect, GemClientStateModel.Disconnected);

            _state.Configure(GemClientStateModel.Selected)
                .Permit(GemClientStateTrigger.EstablishCommunication, GemClientStateModel.ControlOffLine)
                .Permit(GemClientStateTrigger.Disconnect, GemClientStateModel.Disconnected);

            _state.Configure(GemClientStateModel.ControlOffLine)
                .Permit(GemClientStateTrigger.GoOnline, GemClientStateModel.ControlOnline)
                .Permit(GemClientStateTrigger.Disconnect, GemClientStateModel.Disconnected);

            _state.Configure(GemClientStateModel.ControlOnline)
                .Permit(GemClientStateTrigger.GoOffline, GemClientStateModel.ControlOffLine)
                .Permit(GemClientStateTrigger.Disconnect, GemClientStateModel.Disconnected);
        }

        /// <summary>
        /// Both sides send S1F13 at the same time, whichever is answered first establishes communication
        /// </summary>
        private protected override bool IsDone(GemClientStateTrigger trigger)
            => trigger switch
            {
                GemClientStateTrigger.EstablishCommunication => IsMoreThan(GemClientStateModel.ControlOffLine),
                GemClientStateTrigger.GoOnline => IsExact(GemClientStateModel.ControlOnline),
                GemClientStateTrigger.GoOffline => IsExact(GemClientStateModel.ControlOffLine),
                _ => false
            };

        private protected override Task OnChanged(GemClientStateModel from, GemClientStateModel to) => _kernel.NotifyAsync(x => x.StateChanged(from, to));

        private protected override Task ReportAsync(SecsGemException error) => _kernel.ReportAsync(error);
    }
}
