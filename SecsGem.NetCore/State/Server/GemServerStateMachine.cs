using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Event.Server;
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

        /// <param name="expected">Only change it if it still is this one</param>
        /// <returns>The choice before</returns>
        internal async Task<GemServerStateModel> Choose(GemServerStateModel choice, GemServerStateModel? expected = null)
        {
            var before = choice;
            await _change.ExecuteAsync(() =>
            {
                before = Choice;
                if (expected == null || expected == before) Choice = choice;
                return Task.CompletedTask;
            });
            return before;
        }

        public async Task<bool> TriggerAsync(GemServerStateTrigger trigger, bool force)
        {
            try
            {
                var key = KeyValuePair.Create(Current, trigger);
                if (!_transition.TryGetValue(key, out var destination))
                {
                    await _kernel.Emit(new SecsGemErrorEvent
                    {
                        Message = $"Invalid state transition {Current}: {trigger}"
                    });
                    return false;
                }

                var old = Current;
                var res = await _kernel.Emit(new SecsGemServerStateChangeEvent
                {
                    OldState = old,
                    Trigger = trigger,
                    NewState = destination,
                    Force = force
                });

                if (!res.Accept && !force) return false;

                var changed = false;
                var stale = false;
                await _change.ExecuteAsync(async () =>
                {
                    // The operator or the connection may have been faster while the event was handled
                    var needsChoice = destination >= GemServerStateModel.ControlOnlineLocal || destination == GemServerStateModel.ControlEquipmentOffLine;
                    if (needsChoice && destination != Choice) return;
                    stale = Current != old;
                    if (stale) return;
                    await _state.FireAsync(trigger);
                    changed = true;
                });

                if (stale) return await TriggerAsync(trigger, force);
                if (changed) await _kernel.OnStateChanged(old, destination);
                return changed;
            }
            catch
            {
                return false;
            }
        }
    }
}