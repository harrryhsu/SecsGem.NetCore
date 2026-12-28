using Secs4Net;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Helper;
using System.Collections.Concurrent;
using System.Globalization;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Function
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

        private readonly ConcurrentDictionary<SecsId, Trace> _traces = new();

        private sealed record Trace(Item Request, CancellationTokenSource Cts);

        public TraceRunner(SecsGemServer kernel)
        {
            _kernel = kernel;
        }

        public Item ToItem() => L(_traces.Values.Select(x => x.Request).ToArray());

        /// <param name="request">Body of S2F23</param>
        /// <returns>TIAACK</returns>
        public byte Start(Item request)
        {
            var id = request[0].ToId();
            var total = Number(request[2]);
            if (total == 0)
            {
                Stop(id);
                return 0;
            }

            var feature = _kernel.Feature.Current;
            var variables = request[4].Items.Select(x => x.ToId()).ToList();
            var size = Number(request[3]);
            if (variables.Count == 0 || variables.Any(x => feature.FindVariable(x) is not StatusVariable)) return 4;
            if (!TryParsePeriod(request[1].ToText(), out var period)) return 3;
            if (size == 0 || size > total || size > (ulong)(MaxValuesPerMessage / variables.Count)) return 5;
            if (_traces.Count >= MaxTraces && !_traces.ContainsKey(id)) return 2;

            Stop(id);
            // The received message is gone after the reply
            var trace = new Trace(ItemHelper.Decode(request.Encode()), new());
            _traces[id] = trace;
            _ = Task.Run(() => Run(id, trace, variables, period, total, (int)size));
            return 0;
        }

        public void Dispose()
        {
            foreach (var id in _traces.Keys) Stop(id);
        }

        private void Stop(SecsId id)
        {
            if (_traces.TryRemove(id, out var trace)) trace.Cts.Cancel();
        }

        private async Task Run(SecsId id, Trace trace, List<SecsId> ids, TimeSpan period, ulong total, int groupSize)
        {
            var buffered = 0L;
            try
            {
                using var timer = new PeriodicTimer(period);
                var values = new List<Item>();
                var sample = 0UL;

                while (sample < total && await timer.WaitForNextTickAsync(trace.Cts.Token))
                {
                    // Nobody to tell
                    if (!_kernel.State.IsReadable && !_kernel.Spool.Active) continue;

                    // Every time again, the values change. Empty if it was removed.
                    var feature = _kernel.Feature.Current;
                    foreach (var value in await _kernel.Variables.Read(ids.Select(x => feature.FindVariable(x) ?? new Variable { Id = x }).ToList()))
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
                        SecsItem = L(id.ToItem(), sample <= uint.MaxValue ? U4((uint)sample) : U8(sample), A(DateTime.Now.ToSecsTime(_kernel._option.TimeFormat)), L(values.ToArray()))
                    };
                    values.Clear();
                    try
                    {
                        await _kernel.Spool.SendAsync(message);
                    }
                    catch (SecsGemException) { } // Already reported, the next sample may work again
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
            }

            // Done or failed, a cancelled one is already gone
            try
            {
                if (_traces.TryRemove(new(id, trace))) _kernel.SaveSettings("traces");
            }
            catch (Exception ex)
            {
                await _kernel.ReportAsync(new SecsGemException($"Trace {id} not removed", ex));
            }
        }

        private static int CountItems(Item item) => item.Format == SecsFormat.List ? 1 + item.Items.Sum(CountItems) : 1;

        private static ulong Number(Item item) => ulong.Parse(item.ToText() ?? "", CultureInfo.InvariantCulture);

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
