using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore
{
    public class GemServerFunction
    {
        private readonly SecsGemServer _kernel;

        public GemServerFunction(SecsGemServer kernel)
        {
            _kernel = kernel;
        }

        /// <summary>
        /// S1F13 Establish communication, sent automatically after the host connected
        /// </summary>
        /// <returns>If the host accepted it</returns>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task<bool> S1F13EstablishCommunicationRequest(CancellationToken ct = default)
        {
            var reply = await _kernel.SendAsync(1, 13, L(
                A(_kernel.Feature.Device.Model),
                A(_kernel.Feature.Device.Revision)
            ), ct);

            var ack = await SecsGemTransactionException.Guard("the host", () => Task.FromResult(reply.Root[0].ToByte()));
            if (ack == 0)
            {
                await _kernel.State.EstablishAsync();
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
        /// <returns>True if the host has the alarm or it is spooled, false if the host does not get it: offline, the alarm is disabled, or the connection is lost and the host did not ask for spooling</returns>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public Task<bool> S5F1AlarmReportSend(SecsId id, CancellationToken ct = default)
        {
            return S5F1AlarmReportSend(id, true, ct);
        }

        /// <summary>
        /// S5F1 Set or clear alarm, the message is sent if the alarm is enabled, then its collection event if that is enabled
        /// </summary>
        /// <returns>True if the host has the alarm or it is spooled, false if the host does not get it: offline, the alarm is disabled, or the connection is lost and the host did not ask for spooling</returns>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task<bool> S5F1AlarmReportSend(SecsId id, bool active, CancellationToken ct = default)
        {
            var alarm = _kernel.Feature.Edit(f =>
            {
                var x = f.Alarms.FirstOrDefault(x => x.Id == id) ?? throw new SecsGemException($"Alarm {id} not found");
                x.Active = active;
                return x;
            });

            var sent = false;
            if (alarm.Enabled)
            {
                sent = await _kernel.Spool.SendAsync(new SecsMessage(5, 1)
                {
                    Body = L(
                        B(alarm.Alcd),
                        alarm.Id.ToValue(),
                        A(alarm.Description)
                    )
                }, ct: ct);
            }

            var eventId = active ? alarm.SetEventId : alarm.ClearEventId;
            if (eventId.IsEmpty) eventId = _kernel.Feature.IdOf(active ? GemEvent.AlarmSet : GemEvent.AlarmClear);
            if (!eventId.IsEmpty) await SendEvent(Find(eventId), ById(new() { [GemVariable.AlarmId] = alarm.Id }), ct: ct);
            return sent;
        }

        /// <summary>
        /// S10F1 Send single line terminal display
        /// </summary>
        /// <returns>Terminal display result</returns>
        /// <exception cref="SecsGemInvalidOperationException"></exception>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task<SecsAck.ACKC10> S10F1TerminalRequest(byte id, string text, CancellationToken ct = default)
        {
            if (!_kernel.State.IsOnline) throw new SecsGemInvalidOperationException();

            var reply = await _kernel.SendAsync(10, 1, L(
                B(id),
                A(text)
            ), ct);

            var code = await SecsGemTransactionException.Guard("the host", () => Task.FromResult(reply.Root.ToByte()));
            return (SecsAck.ACKC10)code;
        }

        /// <summary>
        /// S6F11 Send collection event, message is only sent if the event is enabled, ReadVariables is called for the status variables of the linked reports
        /// </summary>
        /// <param name="values">Values of this event's data variables, by id. They are only sent with this event and not kept, those left out are sent empty.</param>
        /// <returns>True if the host has it or it is spooled, false if the host does not get it: offline, disabled, or the connection is lost and the host did not ask for spooling</returns>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task<bool> S6F11EventReportSend(SecsId id, IReadOnlyDictionary<SecsId, SecsValue> values = null, CancellationToken ct = default)
        {
            return await SendEvent(Find(id), values, ct: ct);
        }

        private ICollectionEvent Find(SecsId id) => _kernel.Feature.CollectionEvents.FirstOrDefault(x => x.Id == id) ?? throw new SecsGemException($"Collection event {id} not found");

        private async Task<bool> SendEvent(ICollectionEvent ce, IReadOnlyDictionary<SecsId, SecsValue> values = null, bool force = false, CancellationToken ct = default)
        {
            if (ce == null || !ce.Enabled) return false;
            // Do not bother the equipment with ReadVariables for nothing
            if (!_kernel.Spool.IsReady(force)) return false;

            return await _kernel.Spool.SendAsync(new SecsMessage(6, 11)
            {
                Body = L(
                    U4(0),
                    ce.Id.ToValue(),
                    await GetReports(ce, values)
                )
            }, force, ct);
        }

        /// <summary>
        /// Send a standard event in the background, it is not an error if there is no host
        /// </summary>
        internal void Raise(GemEvent id, Dictionary<GemVariable, SecsValue> values = null)
        {
            // A failure is reported by AfterMessage
            _kernel.AfterMessage(async () =>
            {
                // Not an error, standard events can be left out
                var ceid = _kernel.Feature.IdOf(id);
                if (ceid.IsEmpty) return;
                // This one is about being offline, so it is sent anyway
                await SendEvent(Find(ceid), ById(values), force: id == GemEvent.ControlOffline);
            });
        }

        /// <summary>
        /// Values of standard variables by the id they have
        /// </summary>
        private Dictionary<SecsId, SecsValue> ById(Dictionary<GemVariable, SecsValue> values) => values?
            .Select(x => (Id: _kernel.Feature.IdOf(x.Key), x.Value))
            .Where(x => !x.Id.IsEmpty)
            .ToDictionary(x => x.Id, x => x.Value);

        /// <summary>
        /// Values to fill a report with, in the order of the variables. S1F3 and traces are filled the same way.
        /// A value given with the event wins. Status variables come from one ReadVariables call, constants are their value in the feature,
        /// data variables are empty outside their event.
        /// </summary>
        /// <param name="values">Values that belong to the event being sent, by variable id</param>
        /// <returns>Empty for the status variables if the equipment failed to read them</returns>
        internal async Task<SecsValue[]> GetReportValues(IReadOnlyList<IVariable> variables, IReadOnlyDictionary<SecsId, SecsValue> values = null)
        {
            values ??= new Dictionary<SecsId, SecsValue>();
            // Copies, so messages that are read at the same time do not mix. One call for all of them.
            var own = variables.Where(x => x is IStatusVariable && !values.ContainsKey(x.Id)).DistinctBy(x => x.Id).ToDictionary(x => x.Id, x => ((Variable)x).Copy());
            var ok = own.Count == 0 || await _kernel.NotifyAsync(x => x.ReadVariables(own.Values.ToList()));

            SecsValue GetValue(IVariable x)
            {
                if (values.TryGetValue(x.Id, out var value)) return value;
                // Only has a value with its event
                if (x is IDataVariable) return default;
                if (x is IStatusVariable) return ok ? own[x.Id].Value : default;
                return x.Value;
            }

            return variables.Select(GetValue).ToArray();
        }

        /// <summary>
        /// Read the variables of the linked reports and build the report list of S6F11 and S6F16
        /// </summary>
        /// <param name="values">Values that belong to this event, by variable id</param>
        internal async Task<SecsValue> GetReports(ICollectionEvent ce, IReadOnlyDictionary<SecsId, SecsValue> values = null)
        {
            // The event and its reports from the same edit
            var f = _kernel.Feature.Current;
            var linked = f.CollectionEvents.FirstOrDefault(x => x.Id == ce.Id)?.CollectionReports ?? new();
            var reports = linked.Select(x => f.CollectionReports.FirstOrDefault(y => y.Id == x)).Where(x => x != null).ToList();
            // All of them at once, so they belong together
            var items = await GetReportValues(reports.SelectMany(x => x.Variables).ToList(), values);

            var next = 0;
            return L(reports.Select(x =>
            {
                var report = items[next..(next + x.Variables.Count)];
                next += x.Variables.Count;
                return L(x.Id.ToValue(), L(report));
            }).ToArray());
        }

        /// <summary>
        /// The operator changed an equipment constant, tells the host and keeps the value
        /// </summary>
        /// <exception cref="ArgumentException">The value does not fit the type or the limits</exception>
        /// <exception cref="SecsGemException">The value could not be stored, it is not kept and the host is not told</exception>
        public void SetEquipmentConstant(SecsId id, SecsValue value)
        {
            var ec = _kernel.Feature.Edit(f =>
            {
                var x = f.EquipmentConstants.FirstOrDefault(x => x.Id == id) ?? throw new SecsGemException($"Equipment constant {id} not found");
                if (!x.IsValid(value, out var converted)) throw new ArgumentException($"{value} is not valid for equipment constant {id}", nameof(value));
                x.Value = converted;
                return x;
            });
            Raise(GemEvent.ConstantChange, new() { [GemVariable.ConstantId] = ec.Id, [GemVariable.ConstantValue] = ec.Value });
        }

        /// <summary>
        /// Report what the equipment is doing, such as idle or executing. The numbers are up to the equipment.
        /// </summary>
        public void SetProcessState(byte state)
        {
            var previous = _kernel.Feature.Edit(f =>
            {
                var old = f.Device.ProcessState;
                if (old != state) (f.Device.PreviousProcessState, f.Device.ProcessState) = (old, state);
                return old;
            });
            if (previous != state) Raise(GemEvent.ProcessStateChange, new() { [GemVariable.ProcessState] = state, [GemVariable.PreviousProcessState] = previous });
        }

        /// <summary>
        /// The operator created, edited or deleted a process program. It is changed in ProcessPrograms, then the event is raised.
        /// For Deleted only the Id of the program is used.
        /// </summary>
        /// <exception cref="ArgumentException">Created for an id that is there, Edited or Deleted for one that is not</exception>
        public void ProcessProgramChanged(ProcessProgram program, ProcessProgramChange change)
        {
            _kernel.Feature.Edit(f =>
            {
                var index = f.ProcessPrograms.FindIndex(x => x.Id == program.Id);
                if (index >= 0 == (change == ProcessProgramChange.Created)) throw new ArgumentException($"Process program {program.Id} can not be {change}", nameof(change));

                if (change == ProcessProgramChange.Deleted) f.ProcessPrograms.RemoveAt(index);
                else if (index >= 0) f.ProcessPrograms[index] = program;
                else f.ProcessPrograms.Add(program);
            });
            Raise(GemEvent.ProcessProgramChange, new() { [GemVariable.ProcessProgramName] = program.Id, [GemVariable.ProcessProgramStatus] = (byte)change });
        }

        /// <summary>
        /// Current value of a standard status variable, as the library knows it. Empty for data variables, they only have a value with their event.
        /// Call it in ReadVariables for the ones you added, or use your own value.
        /// </summary>
        public SecsValue ReadVariableValue(GemVariable standard)
        {
            static SecsValue Ids(IEnumerable<SecsId> ids) => SecsValue.L(ids.Select(x => x.ToValue()));

            var feature = _kernel.Feature;
            var spool = _kernel.Spool;
            return standard switch
            {
                GemVariable.Clock => DateTime.Now.ToSecsTime(_kernel._option.TimeFormat),
                GemVariable.ControlState => (byte)_kernel.State.Control,
                GemVariable.ProcessState => feature.Device.ProcessState,
                GemVariable.PreviousProcessState => feature.Device.PreviousProcessState,
                GemVariable.EventsEnabled => Ids(feature.CollectionEvents.Where(x => x.Enabled).Select(x => x.Id)),
                GemVariable.AlarmsEnabled => Ids(feature.Alarms.Where(x => x.Enabled).Select(x => x.Id)),
                GemVariable.AlarmsSet => Ids(feature.Alarms.Where(x => x.Active).Select(x => x.Id)),
                GemVariable.Model => feature.Device.Model ?? "",
                GemVariable.SoftwareRevision => feature.Device.Revision ?? "",
                GemVariable.SpoolState => (byte)(spool.Active ? 2 : 1),
                GemVariable.SpoolCountActual => spool.Count,
                GemVariable.SpoolCountTotal => spool.Total,
                GemVariable.SpoolStartTime => spool.StartTime,
                GemVariable.SpoolFullTime => spool.FullTime,
                _ => default
            };
        }

        /// <summary>
        /// What the library knows of a variable: ReadVariableValue(variable.Standard) for a standard one, its Value in Feature for the others.
        /// Does not call ReadVariables, so it can be used in there.
        /// </summary>
        public SecsValue ReadVariableValue(IVariable variable) => variable.Standard is GemVariable standard ? ReadVariableValue(standard) : variable.Value;

        /// <summary>
        /// The operator confirmed a terminal message
        /// </summary>
        public void MessageRecognized() => Raise(GemEvent.MessageRecognition);

        /// <summary>
        /// S5F9 Notify host of an equipment exception
        /// </summary>
        /// <returns>True if the host has it or it is spooled, false if the host does not get it: offline, or the connection is lost and the host did not ask for spooling</returns>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task<bool> S5F9ExceptionPostNotify(string id, Exception ex, string recoveryMessage, DateTime timestamp = default, CancellationToken ct = default)
        {
            return await S5F9ExceptionPostNotify(id, ex.GetType().Name, ex.Message, recoveryMessage, timestamp, ct);
        }

        /// <summary>
        /// S5F9 Notify host of an equipment exception
        /// </summary>
        /// <returns>True if the host has it or it is spooled, false if the host does not get it: offline, or the connection is lost and the host did not ask for spooling</returns>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task<bool> S5F9ExceptionPostNotify(string id, string type, string message, string recoveryMessage, DateTime timestamp = default, CancellationToken ct = default)
        {
            if (timestamp == default) timestamp = DateTime.Now;

            return await _kernel.Spool.SendAsync(new SecsMessage(5, 9) { Body = L(
                A(timestamp.ToSecsTime(_kernel._option.TimeFormat)),
                A(id),
                A(type),
                A(message),
                L(
                    (recoveryMessage ?? "")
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
        /// The operator selects remote control. Goes online if the host answers S1F1, without a connection
        /// that is tried again with the next one.
        /// </summary>
        /// <returns>If the equipment is online remote</returns>
        public Task<bool> GoOnlineRemote() => SelectOnline(false);

        /// <summary>
        /// The operator selects local control, the host can read, set up reports, events and so on, but not send commands,
        /// constants or process programs. Goes online if the host answers S1F1,
        /// without a connection that is tried again with the next one.
        /// </summary>
        /// <returns>If the equipment is online local</returns>
        public Task<bool> GoOnlineLocal() => SelectOnline(true);

        private async Task<bool> SelectOnline(bool local)
        {
            await _kernel.State.OperatorOnline(local);
            await AttemptOnline();
            // The operator may have changed their mind while waiting for the host
            return _kernel.State.Control == (local ? GemControlState.OnlineLocal : GemControlState.OnlineRemote);
        }

        /// <summary>
        /// Ask the host if the equipment is supposed to go online by itself
        /// </summary>
        internal async Task AttemptOnline()
        {
            if (!_kernel.State.IsWaitingForHost) return;

            try
            {
                await _kernel.SendAsync(1, 1);
            }
            catch (SecsGemException ex)
            {
                await _kernel.ReportAsync(ex);
                return;
            }
            await _kernel.State.HostAnswered();
        }

        /// <summary>
        /// The operator takes the equipment offline. The host can not bring it online again, not even with a new connection.
        /// </summary>
        /// <returns>False if the operator went online again meanwhile</returns>
        public async Task<bool> GoOffline()
        {
            await _kernel.State.OperatorOffline();
            return _kernel.State.Control == GemControlState.EquipmentOffline;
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
