using Secs4Net;
using SecsGem.NetCore.Connection;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Function;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Handler.Server;
using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Mutex;
using SecsGem.NetCore.State.Server;
using SecsGem.NetCore.Storage;

namespace SecsGem.NetCore
{
    public class SecsGemServer : IHostedService, IAsyncDisposable
    {
        /// <summary>
        /// Variables, events, alarms and so on of the equipment, add them before the server is started
        /// </summary>
        public SecsGemServerFeature Feature { get; }

        public GemServerFunction Function { get; }

        public GemServerStateMachine State { get; }

        public SecsGemServerRequestHandler Handler { get; } = new();

        public event SecsGemEventHandler OnEvent;

        private readonly CancellationTokenSource _cts = new();

        internal readonly SecsGemOption _option;

        private readonly AsyncExecutionLock _lock = new();

        internal SpoolQueue Spool { get; }

        internal TraceRunner Traces { get; }

        private SqliteStorage _storage;

        private ServerSettings _settings;

        private HsmsLink _link;

        private int _disposed;

        public SecsGemServer(SecsGemOption option)
        {
            if (option.Target == null) throw new ArgumentException("Target");

            _option = option;
            Function = new(this);
            Feature = new();
            State = new(this);
            Spool = new(this);
            Traces = new(this);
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
                            await State.TriggerAsync(GemServerStateTrigger.Connect);
                            break;

                        case HsmsLinkState.Selected:
                            if (!await State.TriggerAsync(GemServerStateTrigger.Select))
                            {
                                // Not expected, start over with a new connection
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
                                await State.TriggerAsync(GemServerStateTrigger.Disconnect);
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
                e.Failed = true;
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

        /// <summary>
        /// Send a message the equipment does not need the answer of, or keep it for later if the host wants that
        /// </summary>
        /// <param name="force">Send it while offline too</param>
        internal async Task SendOrSpoolAsync(SecsMessage message, bool force = false, CancellationToken ct = default)
        {
            if (Spool.TryAdd(message)) return;
            var online = State.IsReadable;
            if (!online && !force) throw new SecsGemInvalidOperationException();

            try
            {
                await SendAsync(message, ct);
            }
            catch (SecsGemConnectionException ex) when (online && ex.Code is "not_connected" or "disposed")
            {
                // The connection broke before the state changed
                if (!_cts.IsCancellationRequested) Spool.Activate();
                if (!Spool.TryAdd(message)) throw;
            }
        }

        /// <summary>
        /// Set the values, the equipment is only asked for the ones it owns
        /// </summary>
        internal async Task RefreshAsync(IEnumerable<Variable> variables)
        {
            var all = variables.Distinct().ToList();
            foreach (var x in all.OfType<StatusVariable>().Where(x => x.Standard != null)) x.Value = GetStandard(x.Standard.Value);

            var own = all.Where(x => x.Standard == null).ToList();
            var sv = own.OfType<StatusVariable>().ToList();
            var dv = own.OfType<DataVariable>().ToList();
            if (sv.Count > 0) await Emit(new SecsGemGetStatusVariableEvent { Params = sv });
            if (dv.Count > 0) await Emit(new SecsGemGetDataVariableEvent { Params = dv });
        }

        private object GetStandard(GemVariable variable)
        {
            static Item Ids(IEnumerable<SecsId> ids) => Item.L(ids.Select(x => x.ToItem()).ToArray());

            return variable switch
            {
                GemVariable.Clock => DateTime.Now.ToSecsTime(),
                GemVariable.ControlState => State.Current switch
                {
                    GemServerStateModel.ControlOnlineRemote => (byte)5,
                    GemServerStateModel.ControlOnlineLocal => (byte)4,
                    GemServerStateModel.ControlEquipmentOffLine => (byte)1,
                    _ => (byte)3
                },
                GemVariable.ProcessState => Feature.ProcessState,
                GemVariable.PreviousProcessState => Feature.PreviousProcessState,
                GemVariable.EventsEnabled => Ids(Feature.CollectionEvents.Where(x => x.Enabled).Select(x => x.Id)),
                GemVariable.AlarmsEnabled => Ids(Feature.Alarms.Where(x => x.Enabled).Select(x => x.Id)),
                GemVariable.AlarmsSet => Ids(Feature.Alarms.Where(x => x.Active).Select(x => x.Id)),
                GemVariable.Model => Feature.Device.Model ?? "",
                GemVariable.SoftwareRevision => Feature.Device.Revision ?? "",
                GemVariable.SpoolState => (byte)(Spool.Active ? 2 : 1),
                GemVariable.SpoolCountActual => Spool.Count,
                GemVariable.SpoolCountTotal => Spool.Total,
                GemVariable.SpoolStartTime => Spool.StartTime,
                GemVariable.SpoolFullTime => Spool.FullTime,
                _ => null
            };
        }

        internal void SaveSettings(params string[] keys) => _settings?.Save(keys);

        /// <summary>
        /// Run once the message being handled is answered
        /// </summary>
        internal void AfterMessage(Func<Task> action)
        {
            _ = Task.Run(async () =>
            {
                try
                {
                    await _lock.ExecuteAsync(() => Task.CompletedTask);
                    await action();
                }
                catch (Exception ex)
                {
                    await OnError(new SecsGemException("Error in the background", ex));
                }
            });
        }

        internal async Task OnStateChanged(GemServerStateModel old, GemServerStateModel current, GemServerStateTrigger trigger)
        {
            var wasOnline = old >= GemServerStateModel.ControlOnlineLocal;
            switch (current)
            {
                case GemServerStateModel.Disconnected:
                    if (wasOnline && !_cts.IsCancellationRequested) Spool.Activate();
                    break;

                case GemServerStateModel.ControlOnlineLocal:
                    Function.Raise(GemEvent.ControlLocal);
                    break;

                case GemServerStateModel.ControlOnlineRemote:
                    Function.Raise(GemEvent.ControlRemote);
                    break;

                case GemServerStateModel.ControlEquipmentOffLine:
                case GemServerStateModel.ControlOffLine:
                    if (wasOnline) Function.Raise(GemEvent.ControlOffline);
                    break;
            }

            await Emit(new SecsGemServerStateChangeEvent { OldState = old, Trigger = trigger, NewState = current });

            // Communication is established, unless the handler already went somewhere else
            if (old != GemServerStateModel.Selected || !State.IsExact(GemServerStateModel.ControlOffLine)) return;
            if (State.OperatorOffline) await State.TriggerAsync(GemServerStateTrigger.GoEquipmentOffline);
            else if (_option.InitialControlState > GemServerStateModel.ControlOffLine) AfterMessage(Function.AttemptOnline);
        }

        /// <summary>
        /// S9F13 if the host does not send a process program it asked for
        /// </summary>
        internal async Task ExpectProcessProgram(string id, object grant)
        {
            try
            {
                await Task.Delay(_option.ConversationTimeout, _cts.Token);
                await _lock.ExecuteAsync(async () =>
                {
                    if (!Feature.GrantedProcessPrograms.TryGetValue(id, out var current) || current != grant) return;
                    Feature.GrantedProcessPrograms.Remove(id);
                    await SendAsync(new SecsMessage(9, (byte)HsmsErrorCode.ConversationTimeout, false) { SecsItem = Item.L(Item.A("S07F03"), Item.A(id)) });
                });
            }
            catch (Exception ex) when (ex is OperationCanceledException or SecsGemException) { }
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
            foreach (var x in Feature.EquipmentConstants) x.Value ??= x.Default;
            if (_option.StandardIdStart is uint start) Feature.AddStandard(start);

            Item.ASCIIEncoding = _option.TextEncoding;
            _storage = new(_option.StoragePath);
            Spool.Open(_storage);
            _settings = new(this, _storage);
            var defaults = Feature.EquipmentConstants.Select(x => (Constant: x, x.Value)).ToList();
            var constants = await _settings.Restore();
            if (constants.Count > 0 && OnEvent != null)
            {
                var evt = new SecsGemSetEquipmentConstantEvent { Params = constants };
                await OnEvent.Invoke(this, evt);
                if (evt.Return != SECS_RESPONSE.EAC.Ok)
                {
                    defaults.ForEach(x => x.Constant.Value = x.Value);
                    await Emit(new SecsGemErrorEvent { Message = $"Stored constants refused by the equipment: {evt.Return}, using the defaults" });
                }
            }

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
            Traces.Dispose();
            await Disconnect();
            _storage?.Dispose();
        }
    }
}