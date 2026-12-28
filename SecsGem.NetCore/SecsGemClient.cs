using Secs4Net;
using SecsGem.NetCore.Connection;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Event.Client;
using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Feature.Client;
using SecsGem.NetCore.Function;
using SecsGem.NetCore.Handler.Client;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Mutex;
using SecsGem.NetCore.State.Client;

namespace SecsGem.NetCore
{
    public class SecsGemClient : IAsyncDisposable
    {
        public GemClientDevice Device { get; } = new();

        public GemClientFunction Function { get; }

        public GemClientStateMachine State { get; }

        public SecsGemClientRequestHandler Handler { get; } = new();

        public event SecsGemClientEventHandler OnEvent;

        internal readonly SecsGemOption _option;

        private readonly AsyncExecutionLock _lock = new();

        private HsmsLink _link;

        public SecsGemClient(SecsGemOption option)
        {
            if (option.Target == null) throw new ArgumentException("Target");

            _option = option;
            Function = new(this);
            State = new(this);
        }

        private async Task OnMessage(HsmsLink link, PrimaryMessageWrapper message)
        {
            await _lock.ExecuteAsync(async () =>
            {
                try
                {
                    await Emit(new SecsGemMessageEvent { Message = message.PrimaryMessage });
                    await Handler.Handle(new SecsGemRequestContext<SecsGemClient>(this, link, message));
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
                            await State.TriggerAsync(GemClientStateTrigger.Connect, true);
                            break;

                        case HsmsLinkState.Selected:
                            await State.TriggerAsync(GemClientStateTrigger.Select, true);
                            if (_option.ActiveConnect)
                            {
                                _ = link.RetryAsync(() => State.IsExact(GemClientStateModel.Selected), Function.S1F13EstablishCommunicationsRequest);
                            }
                            break;

                        case HsmsLinkState.Closed:
                            if (!State.IsExact(GemClientStateModel.Disconnected))
                            {
                                await State.TriggerAsync(GemClientStateTrigger.Disconnect, true);
                            }
                            break;
                    }
                }
                catch (Exception ex)
                {
                    await OnError(new SecsGemException("Error during connection handling", ex));
                }
            });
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

        /// <summary>
        /// Connect and select, the client does not reconnect by itself, call this again after the state changed to Disconnected
        /// </summary>
        /// <exception cref="SecsGemConnectionException"></exception>
        public async Task ConnectAsync(CancellationToken ct = default)
        {
            if (_link != null)
            {
                await _link.DisposeAsync();
                await State.WaitForState(GemClientStateModel.Disconnected, ct: ct);
            }

            var link = new HsmsLink(_option, true, OnLinkState, OnMessage, OnError);
            _link = link;
            link.Start();

            try
            {
                await link.Connected.WaitAsync(ct);
            }
            catch
            {
                await link.DisposeAsync();
                throw;
            }
        }

        public async ValueTask DisposeAsync()
        {
            await Disconnect();
        }
    }
}