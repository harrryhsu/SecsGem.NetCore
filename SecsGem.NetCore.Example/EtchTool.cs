using System.Globalization;
using System.Text;

namespace SecsGem.NetCore.Example
{
    public enum ToolState : byte
    {
        Idle = 1,

        Executing,

        Paused
    }

    /// <summary>
    /// How to etch a wafer, sent by the host as text such as "temperature=60;pressure=20"
    /// </summary>
    public record Recipe(double Temperature, double Pressure)
    {
        /// <returns>Null if it is not a recipe, or not one the tool can run</returns>
        public static Recipe Parse(byte[] body)
        {
            var values = Encoding.UTF8.GetString(body).Split(';').Select(x => x.Split('=')).Where(x => x.Length == 2).ToLookup(x => x[0], x => x[1]);
            // Inside of the limits, that is also false for NaN
            double? Get(string name, double min, double max) => double.TryParse(values[name].FirstOrDefault(), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && x >= min && x <= max ? x : null;
            return Get("temperature", 0, 120) is double temperature && Get("pressure", 0, 1000) is double pressure ? new Recipe(temperature, pressure) : null;
        }
    }

    /// <summary>
    /// A simulated etch tool. It knows nothing about SECS/GEM, this would be the control software of your machine.
    /// </summary>
    public class EtchTool
    {
        private const int WafersPerLot = 3;

        private readonly object _lock = new();

        private CancellationTokenSource _stop;

        private volatile bool _chillerBroken;

        public ToolState State { get; private set; } = ToolState.Idle;

        public double Temperature { get; private set; } = 22;

        public double Pressure { get; private set; } = 1000;

        /// <summary>
        /// The tool pauses above it
        /// </summary>
        public double MaxTemperature { get; set; } = 90;

        // Called on the thread that runs the lot, a slow one would hold up the machine
        public event Action<ToolState> StateChanged;

        public event Action<string, string> LotStarted;

        public event Action<string, int, double> WaferDone;

        public event Action<string, bool> LotFinished;

        public event Action<bool> OverheatChanged;

        /// <returns>False if another lot is running</returns>
        public bool Start(string lot, string recipeName, Recipe recipe)
        {
            CancellationTokenSource stop;
            lock (_lock)
            {
                if (_stop != null) return false;
                stop = _stop = new();
            }
            _ = Run(lot, recipeName, recipe, stop);
            return true;
        }

        /// <returns>False if nothing is running</returns>
        public bool Stop()
        {
            lock (_lock)
            {
                _stop?.Cancel();
                return _stop != null;
            }
        }

        /// <summary>
        /// Something to go wrong
        /// </summary>
        public void BreakChiller() => _chillerBroken = true;

        private async Task Run(string lot, string recipeName, Recipe recipe, CancellationTokenSource stop)
        {
            // Return to the caller first
            await Task.Yield();
            var completed = false;
            try
            {
                SetState(ToolState.Executing);
                LotStarted?.Invoke(lot, recipeName);
                Pressure = recipe.Pressure;
                for (var wafer = 1; wafer <= WafersPerLot; wafer++)
                {
                    for (var step = 0; step < 5; step++)
                    {
                        await Task.Delay(100, stop.Token);
                        Temperature = Math.Round(recipe.Temperature + Random.Shared.NextDouble(), 1);
                        if (_chillerBroken) Temperature = MaxTemperature + 5;
                        // Pauses for everything that is not known to be fine
                        if (!(Temperature <= MaxTemperature)) await CoolDown(recipe, stop.Token);
                    }
                    WaferDone?.Invoke(lot, wafer, Temperature);
                }
                completed = true;
            }
            catch (OperationCanceledException) { }
            finally
            {
                Temperature = 22;
                Pressure = 1000;
                lock (_lock) _stop = null;
                stop.Dispose();
                SetState(ToolState.Idle);
                LotFinished?.Invoke(lot, completed);
            }
        }

        private async Task CoolDown(Recipe recipe, CancellationToken stop)
        {
            SetState(ToolState.Paused);
            OverheatChanged?.Invoke(true);
            try
            {
                await Task.Delay(500, stop);
            }
            finally
            {
                _chillerBroken = false;
                Temperature = Math.Min(recipe.Temperature, MaxTemperature);
                OverheatChanged?.Invoke(false);
            }
            SetState(ToolState.Executing);
        }

        private void SetState(ToolState state)
        {
            State = state;
            StateChanged?.Invoke(state);
        }
    }
}
