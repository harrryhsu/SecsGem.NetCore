using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore
{
    /// <summary>
    /// Keeps the messages the host selected with S2F43 while there is no connection, until the host asks for them with S6F23
    /// </summary>
    internal sealed class SpoolQueue : ISpoolState
    {
        // Everything the library sends by itself except stream 1, 9 and 10, which can not be spooled or need the answer
        private static readonly Dictionary<byte, byte[]> Known = new() { [5] = new byte[] { 1, 9 }, [6] = new byte[] { 1, 11 } };

        private readonly SecsGemServer _kernel;

        private readonly object _lock = new();

        private Dictionary<byte, byte[]> _selected = new();

        private ISecsGemStorage _storage;

        private bool _transmitting;

        private long _bytes;

        private bool _active;

        private uint _count;

        private uint _total;

        private string _startTime = "";

        private string _fullTime = "";

        public bool Active { get { lock (_lock) return _active; } }

        public uint Count { get { lock (_lock) return _count; } }

        public uint Total { get { lock (_lock) return _total; } }

        public string StartTime { get { lock (_lock) return _startTime; } }

        public string FullTime { get { lock (_lock) return _fullTime; } }

        public SpoolQueue(SecsGemServer kernel)
        {
            _kernel = kernel;
        }

        public void Open(ISecsGemStorage storage)
        {
            lock (_lock)
            {
                _storage = storage;
                _count = _total = (uint)storage.CountSpool();
                _bytes = storage.GetSpoolBytes();
                _active = _count > 0;
                _startTime = storage.GetSpoolStart() ?? "";
            }
        }

        /// <summary>
        /// Functions the host selected per stream, none for all of them
        /// </summary>
        public Dictionary<byte, byte[]> Selection
        {
            get { lock (_lock) return _selected; }
            set { lock (_lock) _selected = value; }
        }

        /// <summary>
        /// Body of S2F43, replaces the selection
        /// </summary>
        public void Select(IReadOnlyList<SecsValue> streams)
        {
            var selected = streams.ToDictionary(x => (byte)x[0].ToULong(), x => x[1].Items.Select(y => (byte)y.ToULong()).Distinct().ToArray());
            // Stored first, the host relies on it once it has the reply
            _kernel.SaveSpool(selected);
            lock (_lock) _selected = selected;
        }

        /// <returns>STRACK, 0 if the stream can be selected</returns>
        public static byte Check(ulong stream, IEnumerable<ulong> functions)
        {
            if (stream == 1) return 1;
            if (stream > 127 || !Known.TryGetValue((byte)stream, out var known)) return 2;
            if (functions.Any(x => x % 2 == 0)) return 4;
            return (byte)(functions.All(x => known.Any(y => y == x)) ? 0 : 3);
        }

        /// <summary>
        /// The connection is lost while online
        /// </summary>
        public void Activate()
        {
            lock (_lock)
            {
                if (_active || _storage == null || _selected.Count == 0 || _kernel._option.SpoolMax <= 0) return;
                _active = true;
                _count = _total = 0;
                _bytes = 0;
                _startTime = DateTime.Now.ToSecsTime(_kernel._option.TimeFormat);
                _fullTime = "";
            }
            _kernel.Function.Raise(GemEvent.SpoolingActivated);
        }

        /// <summary>
        /// If a message can be sent or kept right now, not if someone took the equipment offline
        /// </summary>
        /// <param name="force">Also while offline</param>
        public bool IsReady(bool force = false)
        {
            var state = _kernel.State;
            if (state.Control < GemControlState.OnlineLocal && !force) return false;

            var communicating = state.Connection == GemConnectionState.Communicating;
            // Nothing may get lost between the change of the state and OnConnectionChanged
            if (!communicating && state.Control >= GemControlState.OnlineLocal && !_kernel.Stopping.IsCancellationRequested) Activate();
            return Active || state.IsOnline || (force && communicating);
        }

        /// <summary>
        /// Send a message the equipment does not need the answer of, or keep it for later if the host wants that
        /// </summary>
        /// <param name="force">Also while offline</param>
        /// <returns>If the host has it or can get it later</returns>
        public async Task<bool> SendAsync(SecsMessage message, bool force = false, CancellationToken ct = default)
        {
            if (!IsReady(force)) return false;
            if (TryKeep(message) is bool kept) return kept;

            var online = _kernel.State.IsOnline;
            // Only this stream is not kept
            if (!online && !(force && _kernel.State.Connection == GemConnectionState.Communicating)) return false;

            try
            {
                await _kernel.SendAsync(message, ct);
                return true;
            }
            catch (SecsGemConnectionException ex) when (ex.Code is SecsGemErrorCode.NotConnected or SecsGemErrorCode.Closed)
            {
                // The connection broke before the state changed
                if (online && !_kernel.Stopping.IsCancellationRequested) Activate();
                return TryKeep(message) ?? false;
            }
        }

        /// <returns>If it is kept, null if it has to be sent</returns>
        private bool? TryKeep(SecsMessage message)
        {
            lock (_lock)
            {
                if (!_active || !_selected.TryGetValue(message.S, out var functions) || (functions.Length > 0 && !functions.Contains(message.F))) return null;

                _total++;
                var body = message.Body?.Encode();
                var size = body?.Length ?? 0;
                while (_count >= _kernel._option.SpoolMax || _bytes + size > _kernel._option.SpoolMaxBytes)
                {
                    if (_fullTime == "") _fullTime = DateTime.Now.ToSecsTime(_kernel._option.TimeFormat);
                    if (!_kernel._option.SpoolOverwrite || size > _kernel._option.SpoolMaxBytes) return false;
                    if (_storage.PeekSpool() is not SpooledMessage oldest) return false;
                    Remove(oldest);
                }
                _storage.AddSpool(DateTime.Now.ToSecsTime(_kernel._option.TimeFormat), message.S, message.F, message.ReplyExpected, body);
                _count++;
                _bytes += size;
                return true;
            }
        }

        /// <returns>RSDA</returns>
        public byte Request(bool purge)
        {
            lock (_lock)
            {
                if (_transmitting) return 1;
                if (!_active) return 2;

                if (purge)
                {
                    _storage.ClearSpool();
                    Deactivate();
                }
                else
                {
                    _transmitting = true;
                    _kernel.AfterMessage(Transmit);
                }
                return 0;
            }
        }

        private async Task Transmit()
        {
            try
            {
                while (_kernel.State.IsOnline)
                {
                    SpooledMessage message;
                    lock (_lock)
                    {
                        message = _storage.PeekSpool();
                        if (message == null)
                        {
                            Deactivate();
                            return;
                        }
                    }

                    SecsValue? body = null;
                    if (message.Body != null)
                    {
                        try
                        {
                            body = SecsValue.Decode(message.Body);
                        }
                        catch (Exception ex) when (ex is SecsValueException or ArgumentException or IndexOutOfRangeException)
                        {
                            await _kernel.ReportAsync(new SecsGemException("Corrupt spooled message", ex));
                            lock (_lock) Remove(message);
                            continue;
                        }
                    }

                    try
                    {
                        await _kernel.SendAsync(new SecsMessage(message.Stream, message.Function, message.ReplyExpected)
                        {
                            Body = body
                        });
                    }
                    catch (SecsGemTransactionException ex) when (ex.Code != SecsGemErrorCode.ReplyTimeout)
                    {
                        // The host has it but does not like it, sending it again would block the ones behind it
                        await _kernel.ReportAsync(ex);
                    }

                    lock (_lock) Remove(message);
                }
            }
            catch (SecsGemException ex)
            {
                await _kernel.ReportAsync(ex);
                _kernel.Function.Raise(GemEvent.SpoolTransmitFailure);
            }
            finally
            {
                lock (_lock) _transmitting = false;
            }
        }

        private void Remove(SpooledMessage message)
        {
            // May already be overwritten
            if (!_storage.RemoveSpool(message.Id)) return;
            _count--;
            _bytes -= message.Body?.Length ?? 0;
        }

        private void Deactivate()
        {
            _active = false;
            _count = 0;
            _bytes = 0;
            _kernel.Function.Raise(GemEvent.SpoolingDeactivated);
        }
    }
}
