using Microsoft.Extensions.Hosting;
using Secs4Net;
using SecsGem.NetCore.Connection;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Function;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Handler.Server;
using SecsGem.NetCore.Mutex;
using SecsGem.NetCore.State.Server;
using SecsGem.NetCore.Storage;

namespace SecsGem.NetCore
{
    /// <summary>
    /// The equipment side, waits for the host to connect. Set Equipment and add what it has with Feature.Edit, then start it.
    /// </summary>
    public class SecsGemServer : SecsGemPeer<ISecsGemEquipment>, IHostedService
    {
        private sealed class NoEquipment : ISecsGemEquipment
        { }

        /// <summary>
        /// Your code, called for everything the library can not do by itself. UseSecsGem sets it with ASP.NET.
        /// </summary>
        public ISecsGemEquipment Equipment { get => UserHandler; set => UserHandler = value; }

        /// <summary>
        /// Variables, events, alarms and so on of the equipment, add them with Feature.Edit before the server is started
        /// </summary>
        public FeatureStore Feature { get; } = new();

        public GemServerFunction Function { get; }

        public GemServerStateMachine State { get; }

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
        /// Commands that are running, also those the host was told finish later. More are refused.
        /// </summary>
        internal SemaphoreSlim Commands { get; } = new(20);

        /// <summary>
        /// Cancelled when the server stops
        /// </summary>
        internal CancellationToken Stopping { get; }

        private readonly CancellationTokenSource _cts = new();

        private SqliteStorage _storage;

        private ServerSettings _settings;

        private int _disposed;

        public SecsGemServer(SecsGemOption option) : base(option, new NoEquipment())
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
            Feature.Edit(f =>
            {
                foreach (var x in f.EquipmentConstants) x.Value ??= x.Default;
                if (_option.StandardIdStart is uint start) f.AddStandard(start);
            });

            Item.ASCIIEncoding = _option.TextEncoding;
            _storage = new(_option.StoragePath);
            Spool.Open(_storage);
            _settings = new(this, _storage);
            await RestoreConstants();

            Listen();
        }

        private async Task RestoreConstants()
        {
            var constants = await _settings.Restore();
            if (constants.Count == 0) return;

            // Nothing to start with if this throws
            var result = await CallAsync(x => x.ApplyConstants(constants.Select(y => y.CopyWith(y.Value)).ToList()));
            if (result == SECS_RESPONSE.EAC.Ok) Feature.Edit(f => f.SetConstants(constants));
            else await ReportAsync(new SecsGemException($"Stored constants refused by the equipment: {result}, using the defaults"));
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
            _option.DebugLog($"SecsGem Listening At {_option.Target}");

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
                    await State.TriggerAsync(GemServerStateTrigger.Connect);
                    break;

                case HsmsLinkState.Selected:
                    if (!await State.TriggerAsync(GemServerStateTrigger.Select))
                    {
                        // Not expected, start over with a new connection
                        await link.DisposeAsync();
                    }
                    else
                    {
                        _ = link.RetryAsync(() => State.IsExact(GemServerStateModel.Selected), Function.S1F13EstablishCommunicationRequest);
                    }
                    break;

                case HsmsLinkState.Closed:
                    _ = Task.Run(ListenAgain);
                    ExpectedProcessPrograms.Clear();
                    if (!State.IsExact(GemServerStateModel.Disconnected)) await State.TriggerAsync(GemServerStateTrigger.Disconnect);
                    break;
            }
        }

        private protected override Task HandleMessage(HsmsLink link, PrimaryMessageWrapper message)
        {
            return Handler.Handle(new SecsGemRequestContext<SecsGemServer>(this, link, message));
        }

        #endregion

        internal void SaveSettings(params string[] keys) => _settings?.Save(keys);

        internal async Task OnStateChanged(GemServerStateModel from, GemServerStateModel to)
        {
            var wasOnline = from >= GemServerStateModel.ControlOnlineLocal;
            switch (to)
            {
                // Still connecting, nothing the equipment can do with it
                case GemServerStateModel.Connected or GemServerStateModel.Selected:
                    return;

                case GemServerStateModel.Disconnected:
                    if (wasOnline && !Stopping.IsCancellationRequested) Spool.Activate();
                    break;

                case GemServerStateModel.ControlOnlineLocal:
                    Function.Raise(GemEvent.ControlLocal);
                    break;

                case GemServerStateModel.ControlOnlineRemote:
                    Function.Raise(GemEvent.ControlRemote);
                    break;

                default:
                    if (wasOnline) Function.Raise(GemEvent.ControlOffline);
                    break;
            }

            await NotifyAsync(x => x.StateChanged(from, to));

            // Communication is established, unless the equipment already went somewhere else
            if (from != GemServerStateModel.Selected || !State.IsExact(GemServerStateModel.ControlOffLine)) return;
            if (State.OperatorOffline) await State.TriggerAsync(GemServerStateTrigger.GoEquipmentOffline);
            else if (_option.InitialControlState > GemServerStateModel.ControlOffLine) AfterMessage(Function.AttemptOnline);
        }
    }
}
