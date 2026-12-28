using Microsoft.Extensions.Options;
using Secs4Net;
using SecsGem.NetCore.Error;
using System.Text;

namespace SecsGem.NetCore.Connection
{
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

        private readonly Func<HsmsLink, PrimaryMessageWrapper, Task> _onMessage;

        private readonly Func<SecsGemException, Task> _onError;

        private readonly CancellationTokenSource _cts = new();

        private readonly TaskCompletionSource _connected = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private readonly TaskCompletionSource _selected = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int _disposed;

        /// <summary>
        /// Completes when TCP is connected, fails if the first attempt failed
        /// </summary>
        public Task Connected => _connected.Task;

        public ushort DeviceId => _option.DeviceId;

        static HsmsLink()
        {
            // secs4net defaults to 7 bit ASCII, which turns units like "°C" into "?C". UTF-8 is identical for plain ASCII.
            Item.ASCIIEncoding = Encoding.UTF8;
        }

        /// <exception cref="System.Net.Sockets.SocketException">Passive mode only, when the port can not be bound</exception>
        public HsmsLink(
            SecsGemOption option,
            bool active,
            Action<HsmsLink, HsmsLinkState> onState,
            Func<HsmsLink, PrimaryMessageWrapper, Task> onMessage,
            Func<SecsGemException, Task> onError
        )
        {
            _option = option;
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
                    await _onMessage(this, message);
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
                    catch (SecsGemException) { } // Already reported by SendAsync
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        await _onError(new SecsGemException("Unexpected reply", ex));
                    }

                    await Task.Delay(3000, _cts.Token);
                }
            }
            catch (OperationCanceledException) { }
        }

        /// <returns>The reply, or null if the message does not expect one</returns>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task<SecsMessage> SendAsync(SecsMessage message, CancellationToken ct = default)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, _cts.Token);
            SecsGemException error;

            try
            {
                var reply = await _session.SendAsync(message, linked.Token).ConfigureAwait(false);
                if (!message.ReplyExpected || (reply.S == message.S && reply.F == message.F + 1)) return reply;

                error = new SecsGemTransactionException(reply, $"Unexpected Reply: {reply}") { Code = "unexpected_reply" };
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                error = new SecsGemConnectionException("Connection Closed") { Code = "disposed" };
            }
            catch (SecsException ex) when (ex.SecsMessage == null)
            {
                error = new SecsGemConnectionException(ex.Message, ex) { Code = "not_connected" };
            }
            catch (SecsException ex) when (ex.SecsMessage == message)
            {
                // Already reported through the logger
                throw new SecsGemConnectionException(ex.Message, ex) { Code = "reply_timeout" };
            }
            catch (SecsException ex)
            {
                var code = ex.SecsMessage.F == 0 ? "abort" : "unexpected_reply";
                error = new SecsGemTransactionException(ex.SecsMessage, $"{ex.Message} {ex.SecsMessage}") { Code = code };
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                error = new SecsGemConnectionException("Message Send Error", ex);
            }
            finally
            {
                // secs4net completes replies on its receive loop, get off it before running user code
                await Task.Yield();
            }

            await _onError(error);
            throw error;
        }

        /// <summary>
        /// Close the link, Separate.req is sent first if selected
        /// </summary>
        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

            try
            {
                // Has to stay the first call, see OnConnectionChanged
                await _connection.DisposeAsync();
            }
            catch (Exception ex)
            {
                _option.DebugLog($"Error while closing connection: {ex}");
            }

            _connected.TrySetException(new SecsGemConnectionException("Connection Closed") { Code = "disposed" });
            _ = _connected.Task.Exception; // Observed, nobody may be waiting for it
            _cts.Cancel();
            _session.Dispose();
            _onState(this, HsmsLinkState.Closed);
        }

        void ISecsGemLogger.MessageIn(SecsMessage msg, int id) => _option.DebugLog($"RECV [{id:X8}] {msg}");

        void ISecsGemLogger.MessageOut(SecsMessage msg, int id) => _option.DebugLog($"SEND [{id:X8}] {msg}");

        void ISecsGemLogger.Debug(string msg) => _option.DebugLog(msg);

        void ISecsGemLogger.Info(string msg) => _option.DebugLog(msg);

        void ISecsGemLogger.Warning(string msg) => _option.DebugLog(msg);

        void ISecsGemLogger.Error(string msg, SecsMessage message, Exception ex)
        {
            if (_disposed != 0) return;

            var error = new SecsGemConnectionException($"{msg} {message}", ex);
            if (_connected.TrySetException(error)) _ = _connected.Task.Exception;

            // Never run user code on secs4net's own loops
            _ = Task.Run(() => _onError(error));
        }
    }
}
