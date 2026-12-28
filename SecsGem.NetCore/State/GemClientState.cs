namespace SecsGem.NetCore.State
{
    public sealed class GemClientState : GemState
    {
        private readonly SecsGemClient _kernel;

        private bool? _online;

        /// <summary>
        /// What the equipment said last, null if it did not say anything since it is connected. The equipment does not report it when
        /// the operator changes it, ask with S1F1AreYouOnline to be sure.
        /// </summary>
        public bool? EquipmentOnline
        {
            get
            {
                lock (_lock) return _online;
            }
        }

        internal GemClientState(SecsGemClient kernel)
        {
            _kernel = kernel;
        }

        internal async Task SetOnlineAsync(bool online)
        {
            lock (_lock)
            {
                // The answer of a connection that is gone
                if (Connection != GemConnectionState.Communicating || _online == online) return;
                _online = online;
            }
            await _kernel.NotifyAsync(x => x.EquipmentOnlineChanged(online));
        }

        private protected override Task OnConnectionChanged(GemConnectionState from, GemConnectionState to)
        {
            if (to == GemConnectionState.Disconnected)
            {
                lock (_lock) _online = null;
            }
            return _kernel.NotifyAsync(x => x.ConnectionChanged(from, to));
        }
    }
}
