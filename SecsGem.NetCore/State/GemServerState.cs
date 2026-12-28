namespace SecsGem.NetCore.State
{
    public sealed class GemServerState : GemState
    {
        private readonly SecsGemServer _kernel;

        private volatile GemControlState _control = GemControlState.HostOffline;

        /// <summary>
        /// The switch of the operator, used when the equipment goes online
        /// </summary>
        private bool _local;

        /// <summary>
        /// Go online by itself as soon as the host answers, until someone goes offline
        /// </summary>
        private bool _wantOnline;

        /// <summary>
        /// Stays the same when the connection is lost
        /// </summary>
        public GemControlState Control => _control;

        /// <summary>
        /// The host can read and set up the equipment
        /// </summary>
        public bool IsOnline => Connection == GemConnectionState.Communicating && Control >= GemControlState.OnlineLocal;

        /// <summary>
        /// The host can send commands, constants and process programs
        /// </summary>
        public bool CanOperate => Connection == GemConnectionState.Communicating && Control == GemControlState.OnlineRemote;

        /// <summary>
        /// The host has to be asked with S1F1 before going online
        /// </summary>
        internal bool IsWaitingForHost
        {
            get
            {
                lock (_lock) return _wantOnline && Connection == GemConnectionState.Communicating && Control == GemControlState.HostOffline;
            }
        }

        private GemControlState Online => _local ? GemControlState.OnlineLocal : GemControlState.OnlineRemote;

        internal GemServerState(SecsGemServer kernel)
        {
            _kernel = kernel;
            var initial = kernel._option.InitialControlState;
            _local = initial == GemControlState.OnlineLocal;
            _wantOnline = initial >= GemControlState.OnlineLocal;
            if (initial == GemControlState.EquipmentOffline) _control = initial;
        }

        /// <exception cref="TimeoutException"></exception>
        public Task WaitForControl(GemControlState state, int timeoutMs = 1000, CancellationToken ct = default)
        {
            return WaitFor(() => Control == state, () => $"Still {Control} and not {state}", timeoutMs, ct);
        }

        #region Operator

        /// <summary>
        /// Switches right away if it is online. Otherwise it is up to the host, which has to answer S1F1 or send S1F17.
        /// </summary>
        internal Task OperatorOnline(bool local) => ChangeAsync(from =>
        {
            _local = local;
            _wantOnline = true;
            return from >= GemControlState.OnlineLocal ? Online : GemControlState.HostOffline;
        });

        internal Task OperatorOffline() => ChangeAsync(_ =>
        {
            _wantOnline = false;
            return GemControlState.EquipmentOffline;
        });

        #endregion

        #region Host

        /// <summary>
        /// S1F1 is answered, someone may have gone offline meanwhile
        /// </summary>
        internal Task HostAnswered() => ChangeAsync(from => IsWaitingForHost ? Online : from);

        /// <returns>If this brought it online</returns>
        internal Task<bool> HostOnline() => ChangeAsync(from => Connection == GemConnectionState.Communicating && from == GemControlState.HostOffline ? Online : from);

        internal Task HostOffline() => ChangeAsync(from =>
        {
            if (Connection != GemConnectionState.Communicating) return from;
            _wantOnline = false;
            return from >= GemControlState.OnlineLocal ? GemControlState.HostOffline : from;
        });

        #endregion

        private async Task<bool> ChangeAsync(Func<GemControlState, GemControlState> next)
        {
            GemControlState from, to;
            lock (_lock)
            {
                from = _control;
                _control = to = next(from);
            }
            if (from == to) return false;

            await _kernel.OnControlChanged(from, to);
            return true;
        }

        private protected override Task OnConnectionChanged(GemConnectionState from, GemConnectionState to) => _kernel.OnConnectionChanged(from, to);
    }
}
