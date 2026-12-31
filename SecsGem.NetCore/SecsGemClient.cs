using SecsGem.NetCore.Handler;
using System.Collections.Concurrent;

namespace SecsGem.NetCore
{
    /// <summary>
    /// The host side, connects to the equipment
    /// </summary>
    public class SecsGemClient : SecsGemPeer<ISecsGemHost>
    {
        private sealed class NoHost : ISecsGemHost
        { }

        public GemClientDevice Device { get; } = new();

        public GemClientFunction Function { get; }

        public GemClientState State { get; }

        public SecsGemClientRequestHandler Handler { get; }

        /// <summary>
        /// Variables of the reports, S6F11 only has their values
        /// </summary>
        internal ConcurrentDictionary<SecsId, SecsId[]> Reports { get; } = new();

        /// <param name="host">Your code, called for what the equipment reports</param>
        public SecsGemClient(SecsGemOption option, ISecsGemHost host = null) : base(option, host ?? new NoHost())
        {
            Function = new(this);
            State = new(this);
            Handler = new(this);
        }

        /// <summary>
        /// Connect and establish communication, gives up if that takes longer than SecsGemOption.T3. The equipment may still be offline
        /// after that, see S1F17RequestOnline. The client does not reconnect by itself, call this again after ConnectionChanged to
        /// Disconnected. Do not await it inside of a method of Host, messages wait until that method returns.
        /// </summary>
        /// <exception cref="SecsGemConnectionException"></exception>
        public async Task ConnectAsync(CancellationToken ct = default)
        {
            if (_link != null)
            {
                await _link.DisposeAsync();
                await State.WaitForConnection(GemConnectionState.Disconnected, int.MaxValue, ct);
            }

            var link = Open(true);
            try
            {
                await link.Connected.WaitAsync(ct);
                await WaitForCommunication(link, ct);
            }
            catch
            {
                await link.DisposeAsync();
                throw;
            }
        }

        private async Task WaitForCommunication(HsmsLink link, CancellationToken ct)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, link.Closed);
            try
            {
                await State.WaitForConnection(GemConnectionState.Communicating, _option.T3, linked.Token);
            }
            catch (TimeoutException ex)
            {
                throw new SecsGemConnectionException("Communication not established", ex, SecsGemErrorCode.NotEstablished);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new SecsGemConnectionException("Connection closed", code: SecsGemErrorCode.Closed);
            }
        }

        internal override async Task<SecsMessage> SendAsync(SecsMessage message, CancellationToken ct = default)
        {
            try
            {
                return await base.SendAsync(message, ct);
            }
            catch (SecsGemTransactionException ex) when (ex.Code == SecsGemErrorCode.Aborted && State.EquipmentOnline != false)
            {
                // The operator may have taken the equipment offline, that is not reported. Stream 1 is only aborted while offline,
                // other messages also in local control, so ask.
                if (message.S == 1) await State.SetOnlineAsync(false);
                else
                {
                    try { await Function.S1F1AreYouOnline(ct); }
                    catch (SecsGemException) { }
                    catch (OperationCanceledException) { }
                }
                throw;
            }
        }

        private protected override async Task HandleLinkState(HsmsLink link, HsmsLinkState state)
        {
            switch (state)
            {
                case HsmsLinkState.Connected:
                    await State.MoveToAsync(GemConnectionState.Connected);
                    break;

                case HsmsLinkState.Selected:
                    await State.MoveToAsync(GemConnectionState.Selected);
                    _ = link.RetryAsync(() => State.Connection == GemConnectionState.Selected, Function.S1F13EstablishCommunicationsRequest);
                    break;

                case HsmsLinkState.Closed:
                    await State.MoveToAsync(GemConnectionState.Disconnected);
                    break;
            }
        }

        private protected override Task HandleMessage(HsmsLink link, HsmsRequest message)
        {
            return Handler.Handle(new SecsGemRequestContext<SecsGemClient>(this, link, message));
        }

        public override async ValueTask DisposeAsync()
        {
            await base.DisposeAsync();
            Handler.Dispose();
        }
    }
}
