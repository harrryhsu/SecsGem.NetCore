using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SecsGem.NetCore.Handler;

namespace SecsGem.NetCore
{
    /// <summary>
    /// The equipment side, waits for the host to connect. Give what it has to the constructor, then start it.
    /// </summary>
    public class SecsGemServer : SecsGemPeer<ISecsGemEquipment>, IHostedService
    {
        private sealed class NoEquipment : ISecsGemEquipment
        { }

        /// <summary>
        /// Variables, events, alarms and so on of the equipment, as set up in the constructor. Change them at runtime with Function.
        /// </summary>
        public FeatureStore Feature { get; } = new();

        public GemServerFunction Function { get; }

        public GemServerState State { get; }

        public SecsGemServerRequestHandler Handler { get; }

        /// <summary>
        /// Spooling, read only. Function.ReadStandardVariableValue gives it in the format of the standard variables.
        /// </summary>
        public ISpoolState Spooling => Spool;

        internal SpoolQueue Spool { get; }

        internal TraceRunner Traces { get; }

        /// <summary>
        /// Cancelled when the server stops
        /// </summary>
        internal CancellationToken Stopping { get; }

        private readonly CancellationTokenSource _cts = new();

        private ISecsGemStorage _storage;

        private ServerSettings _settings;

        private int _disposed;

        /// <param name="equipment">Your code, called for everything the library can not do by itself. Null does only that, AddSecsGem gives it with DI.</param>
        /// <param name="setup">Adds what the equipment has: variables, events, alarms, constants, commands, process programs</param>
        /// <exception cref="ArgumentException">A mistake in setup, such as an id used twice</exception>
        public SecsGemServer(SecsGemOption option, ISecsGemEquipment equipment = null, Action<SecsGemServerFeature> setup = null) : base(option, equipment ?? new NoEquipment())
        {
            if (setup != null) Feature.Edit(setup);
            Stopping = _cts.Token;
            Function = new(this);
            State = new(this);
            Handler = new(this);
            Spool = new(this);
            Traces = new(this);
        }

        #region Start and stop

        public Task StartAsync() => StartAsync(CancellationToken.None);

        public async Task StartAsync(CancellationToken ct)
        {
            SecsValue.TextEncoding = _option.TextEncoding;
            _storage = _option.Storage ?? new MemoryStorage();
            Spool.Open(_storage);
            _settings = new(this, _storage);
            await RestoreFeature();

            Listen();
        }

        /// <summary>
        /// Take over what the host set the last time, before the host can see anything.
        /// Saving starts at the end: before, saving one part would write the defaults of the parts not restored yet over the stored ones.
        /// </summary>
        /// <exception cref="Exception">ValidateConstants or ApplyConstants threw, there is nothing to start with</exception>
        private async Task RestoreFeature()
        {
            var constants = await _settings.Restore();
            if (constants.Count > 0)
            {
                List<EquipmentConstant> Copies() => constants.Select(x => x.CopyWith(x.Value)).ToList();
                var result = await CallAsync(x => x.ValidateConstants(Copies()));
                if (result == SecsAck.EAC.Ok)
                {
                    Feature.Edit(f => f.SetConstants(constants));
                    await CallAsync(async x =>
                    {
                        await x.ApplyConstants(Copies());
                        return true;
                    });
                }
                else
                {
                    await ReportAsync(new SecsGemException($"Stored constants refused by the equipment: {result}, using the defaults"));
                }
            }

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
            await _listening;
            await base.DisposeAsync();
            Handler.Dispose();
            _storage?.Dispose();
        }

        #endregion

        #region Connection

        private volatile Task _listening = Task.CompletedTask;

        private void Listen()
        {
            if (Stopping.IsCancellationRequested) return;
            var link = Open(false);
            _option.Log(LogLevel.Information, $"SecsGem Listening At {_option.Target}");

            // DisposeAsync may have run before the link was there
            if (Stopping.IsCancellationRequested) link.DisposeAsync().AsTask().GetAwaiter().GetResult();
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
                    await ReportAsync(new SecsGemConnectionException("Listen failed", ex));
                    try { await Task.Delay(1000, Stopping); }
                    catch (OperationCanceledException) { return; }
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
                    await State.MoveToAsync(GemConnectionState.Disconnected);
                    if (!Stopping.IsCancellationRequested) _listening = Task.Run(ListenAgain);
                    break;
            }
        }

        private protected override Task HandleMessage(HsmsLink link, HsmsRequest message)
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
