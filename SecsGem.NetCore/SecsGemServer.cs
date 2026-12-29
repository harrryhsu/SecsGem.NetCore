using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Secs4Net;
using SecsGem.NetCore.Connection;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Function;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Handler.Server;
using SecsGem.NetCore.Mutex;
using SecsGem.NetCore.State;
using SecsGem.NetCore.Storage;

namespace SecsGem.NetCore
{
    /// <summary>
    /// The equipment side, waits for the host to connect. Add what it has with Feature.Edit, then start it.
    /// </summary>
    public class SecsGemServer : SecsGemPeer<ISecsGemEquipment>, IHostedService
    {
        private sealed class NoEquipment : ISecsGemEquipment
        { }

        /// <summary>
        /// Variables, events, alarms and so on of the equipment, add them with Feature.Edit before the server is started
        /// </summary>
        public FeatureStore Feature { get; } = new();

        public GemServerFunction Function { get; }

        public GemServerState State { get; }

        public SecsGemServerRequestHandler Handler { get; } = new();

        internal SpoolQueue Spool { get; }

        internal TraceRunner Traces { get; }

        internal VariableReader Variables { get; }

        /// <summary>
        /// Announced with S7F1, not sent with S7F3 yet. Only used while a message is handled.
        /// </summary>
        internal Dictionary<string, object> ExpectedProcessPrograms { get; } = new();

        // The equipment gets one call of these at a time, see ReplyLater.
        // Locks are always taken in this order: messages, one of these, FeatureStore.
        internal AsyncExecutionLock ConstantsTurn { get; } = new();

        internal AsyncExecutionLock ProcessProgramsTurn { get; } = new();

        internal AsyncExecutionLock TerminalTurn { get; } = new();

        internal AsyncExecutionLock ClockTurn { get; } = new();

        /// <summary>
        /// Cancelled when the server stops
        /// </summary>
        internal CancellationToken Stopping { get; }

        private readonly CancellationTokenSource _cts = new();

        private ISecsGemStorage _storage;

        private ServerSettings _settings;

        private int _disposed;

        /// <param name="equipment">Your code, called for everything the library can not do by itself. Null does only that, UseSecsGem gives it with DI.</param>
        public SecsGemServer(SecsGemOption option, ISecsGemEquipment equipment = null) : base(option, equipment ?? new NoEquipment())
        {
            Stopping = _cts.Token;
            Function = new(this);
            State = new(this);
            Spool = new(this);
            Traces = new(this);
            Variables = new(this);
        }

        #region Start and stop

        public Task StartAsync() => StartAsync(CancellationToken.None);

        public async Task StartAsync(CancellationToken ct)
        {
            Item.ASCIIEncoding = _option.TextEncoding;
            _storage = _option.Storage ?? new MemoryStorage();
            Spool.Open(_storage);
            _settings = new(this, _storage);
            await Restore();
            await StartSaving();

            Listen();
        }

        /// <summary>
        /// Add what GEM requires and take over what the host set the last time, before the host can see anything
        /// </summary>
        private async Task Restore()
        {
            Feature.Edit(f =>
            {
                // Before the stored values, so the equipment sees the defaults of the others while it applies them
                foreach (var x in f.EquipmentConstants.Where(x => x.Value.IsEmpty)) x.Value = x.Default;
                // The stored reports and links may point to these
                if (_option.StandardIdStart is uint start) f.AddStandard(start);
            });

            var constants = await _settings.Restore();
            if (constants.Count == 0) return;

            // Nothing to start with if these throw
            var result = await CallAsync(x => x.ValidateConstants(constants.Select(y => y.CopyWith(y.Value)).ToList()));
            if (result != SECS_RESPONSE.EAC.Ok)
            {
                await ReportAsync(new SecsGemException($"Stored constants refused by the equipment: {result}, using the defaults"));
                return;
            }
            Feature.Edit(f => f.SetConstants(constants));
            await CallAsync(async x =>
            {
                await x.ApplyConstants(constants.Select(y => y.CopyWith(y.Value)).ToList());
                return true;
            });
        }

        /// <summary>
        /// Only now, while restoring each part saved would write the defaults of the parts not restored yet over the stored ones
        /// </summary>
        private async Task StartSaving()
        {
            Feature.Saving = _settings.Save;
            try
            {
                // Refused stored constants are replaced by what the equipment uses
                var current = Feature.Current;
                _settings.Save(current, current);
            }
            catch (SecsGemException ex)
            {
                // Better to run than not at all, the next edit tries again
                await ReportAsync(ex);
            }
        }

        public Task StopAsync() => StopAsync(CancellationToken.None);

        public async Task StopAsync(CancellationToken ct) => await DisposeAsync();

        public override async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;

            _cts.Cancel();
            Traces.Dispose();
            await base.DisposeAsync();
            _storage?.Dispose();
        }

        #endregion

        #region Connection

        private void Listen()
        {
            var link = Open(false);
            _option.Log(LogLevel.Information, $"SecsGem Listening At {_option.Target}");

            // DisposeAsync may have run before the link was there
            if (Stopping.IsCancellationRequested) _ = link.DisposeAsync();
        }

        private async Task ListenAgain()
        {
            while (!Stopping.IsCancellationRequested)
            {
                try
                {
                    Listen();
                    return;
                }
                catch (Exception ex)
                {
                    await ReportAsync(new SecsGemConnectionException("Listen Failure", ex));
                    await Task.Delay(1000);
                }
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
                    if (!await State.MoveToAsync(GemConnectionState.Selected))
                    {
                        // Not expected, start over with a new connection
                        await ReportAsync(new SecsGemException($"Selected while {State.Connection}"));
                        await link.DisposeAsync();
                    }
                    else
                    {
                        _ = link.RetryAsync(() => State.Connection == GemConnectionState.Selected, Function.S1F13EstablishCommunicationRequest);
                    }
                    break;

                case HsmsLinkState.Closed:
                    _ = Task.Run(ListenAgain);
                    ExpectedProcessPrograms.Clear();
                    await State.MoveToAsync(GemConnectionState.Disconnected);
                    break;
            }
        }

        private protected override Task HandleMessage(HsmsLink link, PrimaryMessageWrapper message)
        {
            return Handler.Handle(new SecsGemRequestContext<SecsGemServer>(this, link, message));
        }

        #endregion

        /// <inheritdoc cref="ServerSettings.SaveSpool"/>
        internal void SaveSpool(Dictionary<byte, byte[]> selection) => _settings?.SaveSpool(selection);

        internal async Task OnConnectionChanged(GemConnectionState from, GemConnectionState to)
        {
            var wasOnline = from == GemConnectionState.Communicating && State.Control >= GemControlState.OnlineLocal;
            if (to == GemConnectionState.Disconnected && wasOnline && !Stopping.IsCancellationRequested) Spool.Activate();

            await NotifyAsync(x => x.ConnectionChanged(from, to));

            if (to == GemConnectionState.Communicating) AfterMessage(Function.AttemptOnline);
        }

        internal async Task OnControlChanged(GemControlState from, GemControlState to)
        {
            if (to == GemControlState.OnlineLocal) Function.Raise(GemEvent.ControlLocal);
            else if (to == GemControlState.OnlineRemote) Function.Raise(GemEvent.ControlRemote);
            else if (from >= GemControlState.OnlineLocal) Function.Raise(GemEvent.ControlOffline);

            await NotifyAsync(x => x.ControlChanged(from, to));
        }
    }
}
