using SecsGem.NetCore.Error;
using SecsGem.NetCore.Mutex;
using Stateless;

namespace SecsGem.NetCore.State
{
    public abstract class GemStateMachine<TState, TTrigger> where TState : struct, System.Enum where TTrigger : struct, System.Enum
    {
        private protected readonly StateMachine<TState, TTrigger> _state;

        /// <summary>
        /// Held for the change itself and never while code of the user runs, that may change the state too
        /// </summary>
        private protected readonly AsyncExecutionLock _change = new();

        public TState Current => _state.State;

        private protected GemStateMachine(TState initial)
        {
            _state = new(initial);
        }

        public bool IsExact(TState state) => Current.Equals(state);

        public bool IsMoreThan(TState state) => Current.CompareTo(state) >= 0;

        /// <param name="isIncremental">A state after that one is fine too</param>
        /// <exception cref="TimeoutException"></exception>
        public async Task WaitForState(TState state, int timeoutMs = 1000, bool isIncremental = false, CancellationToken ct = default)
        {
            var end = Environment.TickCount64 + timeoutMs;
            while (!(isIncremental ? IsMoreThan(state) : IsExact(state)))
            {
                ct.ThrowIfCancellationRequested();
                if (Environment.TickCount64 >= end) throw new TimeoutException($"Still {Current} and not {state}");
                await Task.Delay(20, ct);
            }
        }

        /// <returns>If the state changed, OnChanged may have changed it again since</returns>
        internal async Task<bool> TriggerAsync(TTrigger trigger)
        {
            TState from = default, to = default;
            bool valid = false, changed = false;
            await _change.ExecuteAsync(async () =>
            {
                from = Current;
                if (IsDone(trigger))
                {
                    valid = true;
                    return;
                }

                valid = _state.CanFire(trigger);
                if (!valid || !IsWanted(trigger)) return;

                await _state.FireAsync(trigger);
                to = Current;
                changed = true;
            });

            if (!valid) await ReportAsync(new SecsGemException($"Invalid state transition {from}: {trigger}"));
            if (changed) await OnChanged(from, to);
            return changed;
        }

        /// <summary>
        /// Nothing left to do, not an error
        /// </summary>
        private protected virtual bool IsDone(TTrigger trigger) => false;

        private protected virtual bool IsWanted(TTrigger trigger) => true;

        private protected abstract Task OnChanged(TState from, TState to);

        private protected abstract Task ReportAsync(SecsGemException error);
    }
}
