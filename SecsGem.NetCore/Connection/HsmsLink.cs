using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Secs4Net;
using System.Collections.Concurrent;

namespace SecsGem.NetCore
{
    // The only folder that knows secs4net, everything else sees SecsGem.NetCore.SecsMessage and SecsValue
    using RawMessage = Secs4Net.SecsMessage;

    internal enum HsmsLinkState
    {
        Connected,

        Selected,

        Closed
    }

    /// <summary>
    /// One HSMS session on top of secs4net, from connect/listen until the connection drops.
    /// secs4net can reconnect by itself, but it leaks a link test timer per reconnect and can accept twice
    /// when Separate.req and the TCP close race, so a dropped link is disposed and the owner creates a new one.
    /// </summary>
    internal sealed class HsmsLink : ISecsGemLogger, IAsyncDisposable
    {
        private readonly SecsGemOption _option;

        private readonly HsmsConnection _connection;

        private readonly Secs4Net.SecsGem _session;

        private readonly Action<HsmsLink, HsmsLinkState> _onState;

        private readonly Func<HsmsLink, HsmsRequest, Task> _onMessage;

        private readonly Func<SecsGemException, Task> _onError;

        private readonly CancellationTokenSource _cts = new();

        private readonly TaskCompletionSource _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource _selected = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>
        /// System bytes of the messages waiting for a reply
        /// </summary>
        private readonly ConcurrentDictionary<RawMessage, int> _pending = new(ReferenceEqualityComparer.Instance);

        private readonly bool _active;

        private Task _disposing;

        /// <summary>
        /// Completes when TCP is connected, fails if the first attempt failed
        /// </summary>
        public Task Connected => _connected.Task;

        public bool IsClosed => Volatile.Read(ref _disposing) != null;

        /// <summary>
        /// Cancelled when the link is closed
        /// </summary>
        public CancellationToken Closed => _cts.Token;

        /// <summary>
        /// The host connects, the equipment listens
        /// </summary>
        public bool IsHost => _active;

        public ushort DeviceId => _option.DeviceId;

        /// <exception cref="System.Net.Sockets.SocketException">Passive mode only, when the port can not be bound</exception>
        public HsmsLink(
            SecsGemOption option,
            bool active,
            Action<HsmsLink, HsmsLinkState> onState,
            Func<HsmsLink, HsmsRequest, Task> onMessage,
            Func<SecsGemException, Task> onError
        )
        {
            _option = option;
            _active = active;

            // Process wide in secs4net, its default is 7 bit ASCII which turns "°C" into "?C"
            Item.ASCIIEncoding = option.TextEncoding;

            _onState = onState;
            _onMessage = onMessage;
            _onError = onError;

            var options = Options.Create(new SecsGemOptions
            {
                IsActive = active,
                DeviceId = option.DeviceId,
                IpAddress = option.Target.Address.ToString(),
                Port = option.Target.Port,
                SocketReceiveBufferSize = option.TcpBufferSize,
                T3 = option.T3,
                T6 = option.T6,
                T7 = option.T7,
                LinkTestInterval = option.TLinkTest,
            });

            _connection = new(options, this) { LinkTestEnabled = true };
            _connection.ConnectionChanged += OnConnectionChanged;
            _session = new(options, _connection, this);
        }

        public void Start()
        {
            _connection.Start(_cts.Token);
            _ = Task.Run(ReceiveWorker);
        }

        private void OnConnectionChanged(object sender, ConnectionState state)
        {
            switch (state)
            {
                case ConnectionState.Connected:
                    _onState(this, HsmsLinkState.Connected);
                    _connected.TrySetResult();
                    break;

                case ConnectionState.Selected:
                    _onState(this, HsmsLinkState.Selected);
                    _selected.TrySetResult();
                    break;

                case ConnectionState.Retry:
                    // Disposing before this callback returns is what stops secs4net from reconnecting by itself
                    _ = DisposeAsync();
                    break;
            }
        }

        private async Task ReceiveWorker()
        {
            try
            {
                // The peer may send right after Select.rsp, before the owner has been told about the selection
                await _selected.Task.WaitAsync(_cts.Token);

                await foreach (var message in _session.GetPrimaryMessageAsync(_cts.Token))
                {
                    await _onMessage(this, new HsmsRequest(message));
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                _ = _onError(new SecsGemException("Receive worker stopped", ex));
                await DisposeAsync();
            }
        }

        /// <summary>
        /// Repeat until the attempt succeeds, is not needed anymore, or the link is closed
        /// </summary>
        public async Task RetryAsync(Func<bool> needed, Func<CancellationToken, Task<bool>> attempt)
        {
            try
            {
                while (needed())
                {
                    try
                    {
                        if (await attempt(_cts.Token)) return;
                    }
                    catch (SecsGemException ex)
                    {
                        await _onError(ex);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        await _onError(new SecsGemException("Unexpected reply", ex, SecsGemErrorCode.UnexpectedReply));
                    }

                    await Task.Delay(3000, _cts.Token);
                }
            }
            catch (OperationCanceledException) { }
        }

        /// <summary>
        /// A failure is only thrown, not reported: the caller knows of it
        /// </summary>
        /// <returns>The reply, or null if the message does not expect one</returns>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task<SecsMessage> SendAsync(SecsMessage message, CancellationToken ct = default)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _cts.Token);
            var raw = ToRaw(message);

            try
            {
                var reply = await _session.SendAsync(raw, linked.Token).ConfigureAwait(false);
                if (!message.ReplyExpected) return null;
                if (reply.S == message.S && reply.F == message.F + 1) return ToMessage(reply);

                throw new SecsGemTransactionException(ToHeader(reply), $"Unexpected reply: {reply}", code: SecsGemErrorCode.UnexpectedReply);
            }
            catch (SecsValueException ex)
            {
                throw new SecsGemTransactionException(null, $"Unexpected reply to {message}: {ex.Message}", ex, SecsGemErrorCode.UnexpectedReply);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new SecsGemConnectionException("Connection closed", code: SecsGemErrorCode.Closed);
            }
            catch (SecsException ex) when (ex.SecsMessage == null)
            {
                throw new SecsGemConnectionException(ex.Message, ex, SecsGemErrorCode.NotConnected);
            }
            catch (SecsException ex) when (ex.SecsMessage == raw)
            {
                // Only the equipment sends stream 9
                if (!_active && _pending.TryGetValue(raw, out var id)) await ReportTimeout(raw, id);
                throw new SecsGemTransactionException(message, ex.Message, ex, SecsGemErrorCode.ReplyTimeout);
            }
            catch (SecsException ex)
            {
                var code = ex.SecsMessage.F == 0 ? SecsGemErrorCode.Aborted : SecsGemErrorCode.UnexpectedReply;
                throw new SecsGemTransactionException(ToHeader(ex.SecsMessage), $"{ex.Message} {ex.SecsMessage}", ex, code);
            }
            catch (Exception ex) when (ex is not OperationCanceledException and not SecsGemException)
            {
                throw new SecsGemConnectionException("Message not sent", ex, SecsGemErrorCode.SendFailed);
            }
            finally
            {
                _pending.TryRemove(raw, out _);
                // secs4net completes replies on its receive loop, get off it before running the code of the caller
                await Task.Yield();
            }
        }

        private async Task ReportTimeout(RawMessage message, int id)
        {
            try
            {
                await _session.SendAsync(new RawMessage(9, 9, false) { SecsItem = Item.B(GetHeader(message, id)) }, _cts.Token);
            }
            catch (Exception ex)
            {
                _option.Log(LogLevel.Debug, "S9F9 not sent", ex);
            }
        }

        /// <summary>
        /// Header of a message as stream 9 wants it
        /// </summary>
        public byte[] GetHeader(RawMessage message, int id)
        {
            var header = new MessageHeader
            {
                DeviceId = DeviceId,
                ReplyExpected = message.ReplyExpected,
                S = message.S,
                F = message.F,
                MessageType = MessageType.DataMessage,
                Id = id
            };
            ReadOnlySpan<byte> bytes = header;
            return bytes.ToArray();
        }

        /// <summary>
        /// Close the link, Separate.req is sent first if selected
        /// </summary>
        public ValueTask DisposeAsync()
        {
            var task = Volatile.Read(ref _disposing);
            if (task != null) return new ValueTask(task);

            var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var existing = Interlocked.CompareExchange(ref _disposing, done.Task, null);
            if (existing != null) return new ValueTask(existing);
            return new ValueTask(DisposeCoreAsync(done));
        }

        private async Task DisposeCoreAsync(TaskCompletionSource done)
        {
            try
            {
                try
                {
                    // Has to stay the first call, see OnConnectionChanged
                    await _connection.DisposeAsync();
                }
                catch (Exception ex)
                {
                    _option.Log(LogLevel.Warning, "Error while closing connection", ex);
                }

                _connected.TrySetException(new SecsGemConnectionException("Connection closed", code: SecsGemErrorCode.Closed));
                _ = _connected.Task.Exception; // Observed, nobody may be waiting for it
                _cts.Cancel();
                _session.Dispose();
                _onState(this, HsmsLinkState.Closed);
            }
            finally
            {
                done.TrySetResult();
            }
        }

        void ISecsGemLogger.MessageIn(RawMessage msg, int id)
        {
            if (_option.LogsMessages) _option.Log(LogLevel.Debug, $"RECV [{id:X8}] {msg}");
        }

        void ISecsGemLogger.MessageOut(RawMessage msg, int id)
        {
            if (msg.ReplyExpected) _pending[msg] = id;
            if (_option.LogsMessages) _option.Log(LogLevel.Debug, $"SEND [{id:X8}] {msg}");
        }

        void ISecsGemLogger.Debug(string msg) => _option.Log(LogLevel.Debug, msg);

        void ISecsGemLogger.Info(string msg) => _option.Log(LogLevel.Debug, msg);

        void ISecsGemLogger.Warning(string msg) => _option.Log(LogLevel.Warning, msg);

        void ISecsGemLogger.Error(string msg, RawMessage message, Exception ex)
        {
            if (IsClosed) return;

            // A timeout of a message sent, its sender gets the exception. secs4net only passes the text, it names the id.
            if (_pending.Values.Any(id => msg.StartsWith($"T3 Timeout[id=0x{id:X8}]", StringComparison.OrdinalIgnoreCase)))
            {
                _option.Log(LogLevel.Debug, $"{msg} {message}");
                return;
            }

            var error = new SecsGemConnectionException($"{msg} {message}", ex);
            if (_connected.TrySetException(error)) _ = _connected.Task.Exception;

            // The other side crashed or closed with data in flight, ConnectionChanged already tells that
            if (IsLostConnection(ex))
            {
                _option.Log(LogLevel.Debug, $"{msg} {ex.Message}");
                return;
            }

            // Never run user code on secs4net's own loops
            _ = Task.Run(() => _onError(error));
        }

        private static bool IsLostConnection(Exception ex)
        {
            for (; ex != null; ex = ex.InnerException)
            {
                if (ex is System.Net.Sockets.SocketException or IOException) return true;
            }
            return false;
        }

        #region Conversion

        /// <exception cref="SecsValueException">The body is nested too deep</exception>
        internal static SecsMessage ToMessage(RawMessage message) => new(message.S, message.F, message.ReplyExpected)
        {
            Body = message.SecsItem == null ? (SecsValue?)null : SecsValue.FromNetwork(message.SecsItem)
        };

        /// <summary>
        /// Without the body, for a message that is only told about
        /// </summary>
        internal static SecsMessage ToHeader(RawMessage message) => new(message.S, message.F, message.ReplyExpected);

        internal static RawMessage ToRaw(SecsMessage message) => new(message.S, message.F, message.ReplyExpected)
        {
            SecsItem = message.Body?.Item
        };

        #endregion
    }
}
