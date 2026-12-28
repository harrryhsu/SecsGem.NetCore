using Secs4Net;
using SecsGem.NetCore.Connection;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Function;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Handler.Server;
using SecsGem.NetCore.Mutex;
using SecsGem.NetCore.State.Server;

namespace SecsGem.NetCore
{
    public class SecsGemServer : IHostedService, IAsyncDisposable
    {
        public SecsGemServerFeature Feature { get; }

        public GemServerFunction Function { get; }

        public GemServerStateMachine State { get; }

        public SecsGemServerRequestHandler Handler { get; } = new();

        public event SecsGemEventHandler OnEvent;

        private readonly CancellationTokenSource _cts = new();

        internal readonly SecsGemOption _option;

        private readonly AsyncExecutionLock _lock = new();

        private HsmsLink _link;

        private int _disposed;

        public SecsGemServer(SecsGemOption option)
        {
            if (option.Target == null) throw new ArgumentException("Target");

            _option = option;
            Function = new(this);
            Feature = new();
            State = new(this);
        }

        private async Task OnMessage(HsmsLink link, PrimaryMessageWrapper message)
        {
            await _lock.ExecuteAsync(async () =>
            {
                try
                {
                    await Emit(new SecsGemMessageEvent { Message = message.PrimaryMessage });
                    await Handler.Handle(new SecsGemRequestContext<SecsGemServer>(this, link, message));
                }
                catch (Exception ex)
                {
                    await Emit(new SecsGemErrorEvent
                    {
                        Message = "Error during request handling",
                        Exception = new SecsGemException("Error during request handling", ex),
                    });
                }
            });
        }

        private async Task OnError(SecsGemException ex)
        {
            await Emit(new SecsGemErrorEvent
            {
                Message = "Secs Error",
                Exception = ex,
            });
        }

        /// <summary>
        /// Link events are queued on the same lock as the messages, so everything is handled in the order it happened
        /// </summary>
        private void OnLinkState(HsmsLink link, HsmsLinkState state)
        {
            _ = _lock.ExecuteAsync(async () =>
            {
                try
                {
                    switch (state)
                    {
                        case HsmsLinkState.Connected:
                            await State.TriggerAsync(GemServerStateTrigger.Connect, true);
                            break;

                        case HsmsLinkState.Selected:
                            if (!await State.TriggerAsync(GemServerStateTrigger.Select, false))
                            {
                                // secs4net has already accepted the select, dropping the connection is the only way to refuse
                                await link.DisposeAsync();
                            }
                            else if (_option.ActiveConnect)
                            {
                                _ = link.RetryAsync(() => State.IsExact(GemServerStateModel.Selected), Function.S1F13EstablishCommunicationRequest);
                            }
                            break;

                        case HsmsLinkState.Closed:
                            Feature.GrantedProcessPrograms.Clear();
                            if (!State.IsExact(GemServerStateModel.Disconnected))
                            {
                                await State.TriggerAsync(GemServerStateTrigger.Disconnect, true);
                            }
                            _ = Task.Run(ListenAgain);
                            break;
                    }
                }
                catch (Exception ex)
                {
                    await OnError(new SecsGemException("Error during connection handling", ex));
                }
            });
        }

        private void Listen()
        {
            var link = new HsmsLink(_option, false, OnLinkState, OnMessage, OnError);
            _link = link;
            link.Start();
            _option.DebugLog($"SecsGem Listening At {_option.Target}");

            // DisposeAsync may have run before _link was set
            if (_cts.IsCancellationRequested) _ = link.DisposeAsync();
        }

        private async Task ListenAgain()
        {
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    Listen();
                    return;
                }
                catch (Exception ex)
                {
                    await OnError(new SecsGemConnectionException("Listen Failure", ex));
                    await Task.Delay(1000);
                }
            }
        }

        internal async Task<TEvent> Emit<TEvent>(TEvent e) where TEvent : SecsGemEvent
        {
            try
            {
                if (e is SecsGemErrorEvent ex)
                {
                    _option.DebugLog(ex.ToString());
                }

                if (OnEvent != null)
                {
                    _option.DebugLog($"Event emit: {e.Event}");
                    await OnEvent.Invoke(this, e);
                }
            }
            catch (Exception ex)
            {
                if (e.Event == SecsGemEventType.Error)
                {
                    throw;
                }
                else
                {
                    await Emit(new SecsGemErrorEvent
                    {
                        Message = "Event Handler Error",
                        Exception = new SecsGemException("Event Handler Error", ex),
                    });
                }
            }

            return e;
        }

        internal async Task<SecsMessage> SendAsync(SecsMessage message, CancellationToken ct = default)
        {
            var link = _link;
            if (link == null)
            {
                var error = new SecsGemConnectionException("Not connected") { Code = "not_connected" };
                await OnError(error);
                throw error;
            }

            return await link.SendAsync(message, ct);
        }

        internal Task<SecsMessage> SendAsync(byte s, byte f, Item item = null, CancellationToken ct = default)
        {
            return SendAsync(new SecsMessage(s, f) { SecsItem = item }, ct);
        }

        internal async Task Disconnect()
        {
            if (_link != null) await _link.DisposeAsync();
        }

        public async Task StartAsync()
        {
            await StartAsync(CancellationToken.None);
        }

        public async Task StartAsync(CancellationToken ct)
        {
            // Not Emit, a server with half of its variables is worse than one that does not start
            if (OnEvent != null) await OnEvent.Invoke(this, new SecsGemInitEvent());
            Listen();
        }

        public async Task StopAsync()
        {
            await StopAsync(CancellationToken.None);
        }

        public async Task StopAsync(CancellationToken ct)
        {
            await DisposeAsync();
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

            _cts.Cancel();
            await Emit(new SecsGemStopEvent());
            await Disconnect();
        }
    }
}