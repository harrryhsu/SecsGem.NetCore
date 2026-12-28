namespace SecsGem.NetCore.State
{
    public abstract class GemState
    {
        /// <summary>
        /// Held for the change itself and never while code of the user runs, that may change the state too
        /// </summary>
        private protected readonly object _lock = new();

        private volatile GemConnectionState _connection;

        public GemConnectionState Connection => _connection;

        private protected GemState()
        { }

        /// <summary>
        /// Wait until the connection is in that state, or further unless it is Disconnected
        /// </summary>
        /// <exception cref="TimeoutException"></exception>
        public Task WaitForConnection(GemConnectionState state, int timeoutMs = 1000, CancellationToken ct = default)
        {
            return WaitFor(() => state == GemConnectionState.Disconnected ? Connection == state : Connection >= state, () => $"Still {Connection} and not {state}", timeoutMs, ct);
        }

        private protected static async Task WaitFor(Func<bool> condition, Func<string> error, int timeoutMs, CancellationToken ct)
        {
            var end = Environment.TickCount64 + timeoutMs;
            while (!condition())
            {
                ct.ThrowIfCancellationRequested();
                if (Environment.TickCount64 >= end) throw new TimeoutException(error());
                await Task.Delay(20, ct);
            }
        }

        /// <summary>
        /// Follow the connection, one step at a time or back to Disconnected
        /// </summary>
        /// <returns>False if it is not the next step, nothing changed then</returns>
        internal async Task<bool> MoveToAsync(GemConnectionState to)
        {
            GemConnectionState from;
            lock (_lock)
            {
                from = _connection;
                if (to == GemConnectionState.Disconnected ? from == to : to != from + 1) return false;
                _connection = to;
            }
            await OnConnectionChanged(from, to);
            return true;
        }

        /// <summary>
        /// S1F13 is accepted. Both sides send it at the same time, only the first one changes something.
        /// </summary>
        internal Task EstablishAsync() => MoveToAsync(GemConnectionState.Communicating);

        private protected abstract Task OnConnectionChanged(GemConnectionState from, GemConnectionState to);
    }
}
