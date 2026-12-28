using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State.Server;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Function
{
    public class GemServerFunction
    {
        private readonly SecsGemServer _kernel;

        public GemServerFunction(SecsGemServer kernel)
        {
            _kernel = kernel;
        }

        /// <summary>
        /// S1F13 Establish communication to transition into control offline state
        /// </summary>
        /// <returns>If state transition succeeded</returns>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task<bool> S1F13EstablishCommunicationRequest(CancellationToken ct = default)
        {
            var reply = await _kernel.SendAsync(1, 13, L(
                A(_kernel.Feature.Device.Model),
                A(_kernel.Feature.Device.Revision)
            ), ct);

            var ack = reply.SecsItem[0].FirstValue<byte>();
            if (ack == 0)
            {
                if (_kernel.State.IsExact(GemServerStateModel.Selected))
                {
                    await _kernel.State.TriggerAsync(GemServerStateTrigger.EstablishCommunication);
                }
                return true;
            }
            else
            {
                await _kernel.ReportAsync(new SecsGemException("The host refused to establish communication"));
                return false;
            }
        }

        /// <summary>
        /// S5F1 Set alarm, the message is sent if the alarm is enabled, then its collection event if that is enabled
        /// </summary>
        /// <exception cref="SecsGemInvalidOperationException"></exception>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public Task S5F1AlarmReportSend(SecsId id, CancellationToken ct = default)
        {
            return S5F1AlarmReportSend(id, true, ct);
        }

        /// <summary>
        /// S5F1 Set or clear alarm, the message is sent if the alarm is enabled, then its collection event if that is enabled
        /// </summary>
        /// <exception cref="SecsGemInvalidOperationException"></exception>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task S5F1AlarmReportSend(SecsId id, bool active, CancellationToken ct = default)
        {
            var alarm = _kernel.Feature.Edit(f =>
            {
                var x = f.Alarms.FirstOrDefault(x => x.Id == id) ?? throw new SecsGemException("Id not found");
                x.Active = active;
                return x;
            });
            CheckReportable();

            if (alarm.Enabled)
            {
                await _kernel.Spool.SendAsync(new SecsMessage(5, 1)
                {
                    SecsItem = L(
                        B(alarm.Alcd),
                        alarm.Id.ToItem(),
                        A(alarm.Description)
                    )
                }, ct: ct);
            }

            var eventId = active ? alarm.SetEventId : alarm.ClearEventId;
            var ce = eventId.IsEmpty ? FindStandard(active ? GemEvent.AlarmSet : GemEvent.AlarmClear) : Find(eventId);
            await SendEvent(ce, new() { [GemVariable.AlarmId] = alarm.Id }, ct: ct);
        }

        /// <summary>
        /// S10F1 Send single line terminal display
        /// </summary>
        /// <returns>Terminal display result</returns>
        /// <exception cref="SecsGemInvalidOperationException"></exception>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task<SECS_RESPONSE.ACKC10> S10F1TerminalRequest(byte id, string text, CancellationToken ct = default)
        {
            if (!_kernel.State.IsReadable) throw new SecsGemInvalidOperationException();

            var reply = await _kernel.SendAsync(10, 1, L(
                B(id),
                A(text)
            ), ct);

            var code = reply.SecsItem.FirstValue<byte>();
            return (SECS_RESPONSE.ACKC10)code;
        }

        /// <summary>
        /// S6F11 Send collection event, message is only sent if the event is enabled, ReadVariables is called for the variables of the linked reports
        /// </summary>
        /// <exception cref="SecsGemInvalidOperationException"></exception>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task S6F11EventReportSend(SecsId id, CancellationToken ct = default)
        {
            CheckReportable();
            await SendEvent(Find(id), ct: ct);
        }

        private void CheckReportable()
        {
            if (!_kernel.State.IsReadable && !_kernel.Spool.Active) throw new SecsGemInvalidOperationException();
        }

        private ICollectionEvent Find(SecsId id) => _kernel.Feature.CollectionEvents.FirstOrDefault(x => x.Id == id) ?? throw new SecsGemException("Id not found");

        private ICollectionEvent FindStandard(GemEvent id) => _kernel.Feature.CollectionEvents.FirstOrDefault(x => x.Standard == id);

        private async Task SendEvent(ICollectionEvent ce, Dictionary<GemVariable, object> values = null, bool force = false, CancellationToken ct = default)
        {
            if (ce == null || !ce.Enabled) return;
            if (values != null) KeepValues(values);

            await _kernel.Spool.SendAsync(new SecsMessage(6, 11)
            {
                SecsItem = L(
                    U4(0),
                    ce.Id.ToItem(),
                    await GetReports(ce, values)
                )
            }, force, ct);
        }

        /// <summary>
        /// Send a standard event in the background, it is not an error if there is no host
        /// </summary>
        internal void Raise(GemEvent id, Dictionary<GemVariable, object> values = null)
        {
            _kernel.AfterMessage(async () =>
            {
                try
                {
                    await SendEvent(FindStandard(id), values, id == GemEvent.ControlOffline);
                }
                catch (SecsGemException) { } // Already reported
            });
        }

        /// <summary>
        /// The host may ask for the report of the last event later
        /// </summary>
        private void KeepValues(Dictionary<GemVariable, object> values)
        {
            _kernel.Feature.Edit(f =>
            {
                foreach (var x in f.DataVariables)
                {
                    if (x.Standard is GemVariable standard && values.TryGetValue(standard, out var value)) x.Value = value;
                }
            });
        }

        /// <summary>
        /// Read the variables of the linked reports and build the report list of S6F11 and S6F16
        /// </summary>
        /// <param name="values">Values of the standard variables that belong to this event</param>
        internal async Task<Item> GetReports(ICollectionEvent ce, Dictionary<GemVariable, object> values = null)
        {
            var reports = ce.CollectionReports;
            // All of them at once, so they belong together
            var items = await _kernel.Variables.Read(reports.SelectMany(x => x.Variables).ToList(), values);

            var next = 0;
            return L(reports.Select(x =>
            {
                var report = items[next..(next + x.Variables.Count)];
                next += x.Variables.Count;
                return L(x.Id.ToItem(), L(report));
            }).ToArray());
        }

        /// <summary>
        /// The operator changed an equipment constant, tells the host and keeps the value
        /// </summary>
        /// <exception cref="ArgumentException">The value does not fit the type or the limits</exception>
        public void SetEquipmentConstant(SecsId id, object value)
        {
            var ec = _kernel.Feature.Edit(f =>
            {
                var x = f.EquipmentConstants.FirstOrDefault(x => x.Id == id) ?? throw new SecsGemException("Id not found");
                if (!x.TryConvert(value, out var converted)) throw new ArgumentException($"{value} is not valid for equipment constant {id}", nameof(value));
                x.Value = converted;
                return x;
            });
            _kernel.SaveSettings("constants");
            Raise(GemEvent.ConstantChange, new() { [GemVariable.ConstantId] = ec.Id, [GemVariable.ConstantValue] = ec.Value });
        }

        /// <summary>
        /// Report what the equipment is doing, such as idle or executing. The numbers are up to the equipment.
        /// </summary>
        public void SetProcessState(byte state)
        {
            var previous = _kernel.Feature.Edit(f =>
            {
                var old = f.ProcessState;
                if (old != state) (f.PreviousProcessState, f.ProcessState) = (old, state);
                return old;
            });
            if (previous != state) Raise(GemEvent.ProcessStateChange, new() { [GemVariable.ProcessState] = state, [GemVariable.PreviousProcessState] = previous });
        }

        /// <summary>
        /// The operator created, edited or deleted a process program, change it with Feature.Edit first
        /// </summary>
        public void ProcessProgramChanged(string id, ProcessProgramChange change)
        {
            Raise(GemEvent.ProcessProgramChange, new() { [GemVariable.ProcessProgramName] = id, [GemVariable.ProcessProgramStatus] = (byte)change });
        }

        /// <summary>
        /// The operator confirmed a terminal message
        /// </summary>
        public void MessageRecognized() => Raise(GemEvent.MessageRecognition);

        /// <summary>
        /// S5F9 Notify host of an equipment exception
        /// </summary>
        /// <exception cref="SecsGemInvalidOperationException"></exception>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task S5F9ExceptionPostNotify(string id, Exception ex, string recoveryMessage, DateTime timestamp = default, CancellationToken ct = default)
        {
            await S5F9ExceptionPostNotify(id, ex.GetType().Name, ex.Message, recoveryMessage, timestamp, ct);
        }

        /// <summary>
        /// S5F9 Notify host of an equipment exception
        /// </summary>
        /// <exception cref="SecsGemInvalidOperationException"></exception>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task S5F9ExceptionPostNotify(string id, string type, string message, string recoveryMessage, DateTime timestamp = default, CancellationToken ct = default)
        {
            CheckReportable();
            if (timestamp == default) timestamp = DateTime.Now;

            await _kernel.Spool.SendAsync(new SecsMessage(5, 9) { SecsItem = L(
                A(timestamp.ToSecsTime(_kernel._option.TimeFormat)),
                A(id),
                A(type),
                A(message),
                L(
                    recoveryMessage
                        .Chunk(40)
                        .Select(x => A(new string(x)))
                        .ToArray()
                )
            ) }, ct: ct);
        }

        /// <summary>
        /// Send Separate.req and disconnect immediately, the server keeps listening for a new connection
        /// </summary>
        public Task Separate()
        {
            return _kernel.Disconnect();
        }

        /// <summary>
        /// The operator selects remote control. Goes online if the host answers S1F1, without a connection it is used the next time.
        /// </summary>
        /// <returns>If the equipment is online remote</returns>
        public Task<bool> GoOnlineRemote() => SelectOnline(false);

        /// <summary>
        /// The operator selects local control, the host can read, set up reports, events and so on, but not send commands,
        /// constants or process programs. Goes online if the host answers S1F1,
        /// without a connection it is used the next time.
        /// </summary>
        /// <returns>If the equipment is online local</returns>
        public Task<bool> GoOnlineLocal() => SelectOnline(true);

        private async Task<bool> SelectOnline(bool local)
        {
            await _kernel.State.Choose(local ? GemServerStateModel.ControlOnlineLocal : GemServerStateModel.ControlOnlineRemote);
            return await AttemptOnline();
        }

        /// <summary>
        /// Go online the way the operator selected, unless the operator took the equipment offline
        /// </summary>
        internal async Task<bool> AttemptOnline()
        {
            var state = _kernel.State;
            var choice = state.Choice;
            if (choice == GemServerStateModel.ControlEquipmentOffLine) return false;
            if (state.IsExact(choice)) return true;
            if (!state.IsMoreThan(GemServerStateModel.ControlEquipmentOffLine)) return false;

            if (!state.IsReadable)
            {
                try
                {
                    await _kernel.SendAsync(1, 1);
                }
                catch (SecsGemException)
                {
                    return false;
                }
            }

            // Does nothing if the operator changed their mind while waiting for the host
            await state.TriggerAsync(choice == GemServerStateModel.ControlOnlineLocal ? GemServerStateTrigger.GoOnlineLocal : GemServerStateTrigger.GoOnlineRemote);
            return state.IsExact(choice);
        }

        /// <summary>
        /// The operator takes the equipment offline. The host can not bring it online again, not even with a new connection,
        /// and it stays offline without a connection too.
        /// </summary>
        /// <returns>False if the operator went online again meanwhile</returns>
        public async Task<bool> GoOffline()
        {
            var state = _kernel.State;
            await state.Choose(GemServerStateModel.ControlEquipmentOffLine);
            if (state.IsMoreThan(GemServerStateModel.ControlOffLine)) await state.TriggerAsync(GemServerStateTrigger.GoEquipmentOffline);
            return state.OperatorOffline;
        }

        /// <summary>
        /// Send message to host
        /// </summary>
        /// <returns>Reply, or null if the message does not expect one</returns>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public Task<SecsMessage> Send(SecsMessage message, CancellationToken ct = default)
        {
            return _kernel.SendAsync(message, ct);
        }
    }
}