using System.Collections.Concurrent;
using System.Globalization;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore
{
    /// <summary>
    /// Samples status variables on a timer and sends them with S6F1, set up by the host with S2F23
    /// </summary>
    internal sealed class TraceRunner : IDisposable
    {
        // Both come from the network
        private const int MaxTraces = 100;

        private const int MaxValuesPerMessage = 100_000;

        // Rough size of an item object, small values are mostly that
        private const int ItemOverhead = 128;

        /// <summary>
        /// Samples waiting for their group to be complete, all traces together. The host chooses how many, but not how large a value is.
        /// </summary>
        internal long MaxBufferedBytes { get; set; } = 64 * 1024 * 1024;

        private long _buffered;

        private readonly SecsGemServer _kernel;

        // Not kept across restarts, the host sets them up again
        private readonly ConcurrentDictionary<SecsId, CancellationTokenSource> _traces = new();

        public TraceRunner(SecsGemServer kernel)
        {
            _kernel = kernel;
        }

        internal int Count => _traces.Count;

        /// <param name="request">Body of S2F23</param>
        public SecsAck.TIAACK Start(SecsValue request)
        {
            var id = request[0].ToId();
            var total = Number(request[2]);
            if (total == 0)
            {
                Stop(id);
                return SecsAck.TIAACK.Ok;
            }

            var variables = request[4].Items.Select(x => x.ToId()).ToList();
            var size = Number(request[3]);
            if (variables.Count == 0 || variables.Any(x => _kernel.Feature.FindVariable(x) is not IStatusVariable)) return SecsAck.TIAACK.UnknownVariable;
            if (variables.Count > MaxValuesPerMessage) return SecsAck.TIAACK.TooManyVariables;
            if (!TryParsePeriod(request[1].ReadText(), out var period)) return SecsAck.TIAACK.InvalidPeriod;
            if (size == 0 || size > total || size > (ulong)(MaxValuesPerMessage / variables.Count)) return SecsAck.TIAACK.InvalidGroupSize;
            if (_traces.Count >= MaxTraces && !_traces.ContainsKey(id)) return SecsAck.TIAACK.TooManyTraces;

            Stop(id);
            if (_kernel.Stopping.IsCancellationRequested) return SecsAck.TIAACK.Ok;
            var cts = CancellationTokenSource.CreateLinkedTokenSource(_kernel.Stopping);
            _traces[id] = cts;
            _ = Task.Run(() => Run(id, cts, variables, period, total, (int)size));
            return SecsAck.TIAACK.Ok;
        }

        public void Dispose()
        {
            foreach (var id in _traces.Keys) Stop(id);
        }

        private void Stop(SecsId id)
        {
            if (_traces.TryRemove(id, out var cts)) cts.Cancel();
        }

        private async Task Run(SecsId id, CancellationTokenSource cts, List<SecsId> ids, TimeSpan period, ulong total, int groupSize)
        {
            var buffered = 0L;
            try
            {
                using var timer = new PeriodicTimer(period);
                var values = new List<SecsValue>();
                var sample = 0UL;

                while (sample < total && await timer.WaitForNextTickAsync(cts.Token))
                {
                    // Nobody to tell
                    if (!_kernel.Spool.IsReady()) continue;

                    // Every time again, the values change. Empty if it was removed.
                    foreach (var value in await _kernel.Function.GetReportValues(ids.Select(x => _kernel.Feature.FindVariable(x) ?? new Variable { Id = x }).ToList()))
                    {
                        var size = value.Encode().Length + (CountItems(value) * ItemOverhead);
                        buffered += size;
                        if (Interlocked.Add(ref _buffered, size) > MaxBufferedBytes) throw new InvalidOperationException("Too much data to keep, use a smaller group size");
                        values.Add(value);
                    }
                    sample++;
                    if (sample % (ulong)groupSize != 0 && sample != total) continue;

                    var message = new SecsMessage(6, 1, false)
                    {
                        Body = L(id.ToValue(), sample <= uint.MaxValue ? U4((uint)sample) : U8(sample), A(DateTime.Now.ToSecsTime(_kernel._option.TimeFormat)), L(values.ToArray()))
                    };
                    values.Clear();
                    try
                    {
                        await _kernel.Spool.SendAsync(message, ct: cts.Token);
                    }
                    catch (SecsGemException ex)
                    {
                        // The next sample may work again
                        await _kernel.ReportAsync(ex);
                    }
                    finally
                    {
                        // Counts until the message is gone, sending can take a while
                        Interlocked.Add(ref _buffered, -buffered);
                        buffered = 0;
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                await _kernel.ReportAsync(new SecsGemException($"Trace {id} stopped", ex));
            }
            finally
            {
                Interlocked.Add(ref _buffered, -buffered);
                // Done or failed, a cancelled one is already gone
                _traces.TryRemove(new(id, cts));
                cts.Dispose();
            }
        }

        private static int CountItems(SecsValue item) => item.Format == ItemFormat.List ? 1 + item.Items.Sum(CountItems) : 1;

        private static ulong Number(SecsValue item) => ulong.Parse(item.ReadText() ?? "", CultureInfo.InvariantCulture);

        /// <summary>
        /// hhmmss or hhmmsscc
        /// </summary>
        private static bool TryParsePeriod(string text, out TimeSpan period)
        {
            period = default;
            if (text?.Length is not (6 or 8) || !text.All(char.IsAsciiDigit)) return false;

            var parts = text.Chunk(2).Select(x => int.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            period = new TimeSpan(0, parts[0], parts[1], parts[2], parts.Length == 4 ? parts[3] * 10 : 0);
            return period > TimeSpan.Zero;
        }
    }
}
