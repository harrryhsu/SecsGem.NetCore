using Secs4Net;
using SecsGem.NetCore.Connection;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Client;
using SecsGem.NetCore.Function;
using SecsGem.NetCore.Handler.Client;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.State.Client;

namespace SecsGem.NetCore
{
    /// <summary>
    /// The host side, connects to the equipment
    /// </summary>
    public class SecsGemClient : SecsGemPeer<ISecsGemHost>
    {
        private sealed class NoHost : ISecsGemHost
        { }

        /// <summary>
        /// Your code, called for what the equipment reports
        /// </summary>
        public ISecsGemHost Host { get => UserHandler; set => UserHandler = value; }

        public GemClientDevice Device { get; } = new();

        public GemClientFunction Function { get; }

        public GemClientStateMachine State { get; }

        public SecsGemClientRequestHandler Handler { get; } = new();

        public SecsGemClient(SecsGemOption option) : base(option, new NoHost())
        {
            Function = new(this);
            State = new(this);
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

            var link = Open(true);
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

        private protected override async Task HandleLinkState(HsmsLink link, HsmsLinkState state)
        {
            switch (state)
            {
                case HsmsLinkState.Connected:
                    await State.TriggerAsync(GemClientStateTrigger.Connect);
                    break;

                case HsmsLinkState.Selected:
                    await State.TriggerAsync(GemClientStateTrigger.Select);
                    if (_option.ActiveConnect)
                    {
                        _ = link.RetryAsync(() => State.IsExact(GemClientStateModel.Selected), Function.S1F13EstablishCommunicationsRequest);
                    }
                    break;

                case HsmsLinkState.Closed:
                    if (!State.IsExact(GemClientStateModel.Disconnected)) await State.TriggerAsync(GemClientStateTrigger.Disconnect);
                    break;
            }
        }

        private protected override Task HandleMessage(HsmsLink link, PrimaryMessageWrapper message)
        {
            return Handler.Handle(new SecsGemRequestContext<SecsGemClient>(this, link, message));
        }
    }
}
