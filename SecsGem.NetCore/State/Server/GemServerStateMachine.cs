using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Mutex;
using Stateless;

namespace SecsGem.NetCore.State.Server
{
    public class GemServerStateMachine
    {
        private readonly StateMachine<GemServerStateModel, GemServerStateTrigger> _state;

        private readonly Dictionary<KeyValuePair<GemServerStateModel, GemServerStateTrigger>, GemServerStateModel> _transition = new();

        private readonly SecsGemServer _kernel;

        /// <summary>
        /// Held for the change itself and never while an event handler runs, handlers may change the state too
        /// </summary>
        private readonly AsyncExecutionLock _change = new();

        public GemServerStateModel Current => _state.State;

        /// <summary>
        /// What the operator selected last: ControlEquipmentOffLine, ControlOnlineLocal or ControlOnlineRemote. Holds across
        /// connections, the host can only move between ControlOffLine and this one.
        /// </summary>
        internal GemServerStateModel Choice { get; private set; }

        internal bool OnlineLocal => Choice == GemServerStateModel.ControlOnlineLocal;

        internal bool OperatorOffline => Choice == GemServerStateModel.ControlEquipmentOffLine;

        public GemServerStateMachine(SecsGemServer kernel)
        {
            _kernel = kernel;
            _state = new(GemServerStateModel.Disconnected);
            Choice = kernel._option.InitialControlState is GemServerStateModel.ControlOnlineLocal or GemServerStateModel.ControlEquipmentOffLine
                ? kernel._option.InitialControlState
                : GemServerStateModel.ControlOnlineRemote;

            _state.Configure(GemServerStateModel.Disconnected)
                .Permit(GemServerStateTrigger.Connect, GemServerStateModel.Connected)
                .OnEntryAsync(async () =>
                {
                    await _kernel.Disconnect();
                });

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
                .Permit(GemServerStateTrigger.GoOnline, GemServerStateModel.ControlOnlineRemote)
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

            foreach (var state in _state.GetInfo().States)
            {
                foreach (var transition in state.FixedTransitions)
                {
                    var key = KeyValuePair.Create((GemServerStateModel)state.UnderlyingState, (GemServerStateTrigger)transition.Trigger.UnderlyingTrigger);
                    _transition[key] = (GemServerStateModel)transition.DestinationState.UnderlyingState;
                }
            }
        }

        public bool IsExact(GemServerStateModel state)
        {
            return Current == state;
        }

        public bool IsMoreThan(GemServerStateModel state)
        {
            return Current >= state;
        }

        public bool IsOperable => IsExact(GemServerStateModel.ControlOnlineRemote);

        public bool IsReadable => IsMoreThan(GemServerStateModel.ControlOnlineLocal);

        public async Task WaitForState(GemServerStateModel state, int timeoutMs = 1000, bool isIncremental = false, CancellationToken ct = default)
        {
            await TaskHelper.WaitFor(() => isIncremental ? IsMoreThan(state) : IsExact(state), timeoutMs / 100, 100, ct);
        }

        internal Task Choose(GemServerStateModel choice)
        {
            return _change.ExecuteAsync(() =>
            {
                Choice = choice;
                return Task.CompletedTask;
            });
        }

        /// <returns>If the state changed, the StateChange event may have changed it again since</returns>
        public async Task<bool> TriggerAsync(GemServerStateTrigger trigger)
        {
            try
            {
                GemServerStateModel old = default, destination = default;
                var valid = false;
                var changed = false;
                await _change.ExecuteAsync(async () =>
                {
                    old = Current;
                    valid = _transition.TryGetValue(KeyValuePair.Create(old, trigger), out destination);
                    if (!valid) return;

                    var needsChoice = destination >= GemServerStateModel.ControlOnlineLocal || destination == GemServerStateModel.ControlEquipmentOffLine;
                    if (needsChoice && destination != Choice) return;
                    await _state.FireAsync(trigger);
                    changed = true;
                });

                if (!valid) await _kernel.Emit(new SecsGemErrorEvent { Message = $"Invalid state transition {old}: {trigger}" });
                if (!changed) return false;

                await _kernel.OnStateChanged(old, destination, trigger);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
