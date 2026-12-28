using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Client;
using SecsGem.NetCore.Feature.Server;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Function
{
    public class GemClientFunction
    {
        private readonly SecsGemClient _kernel;

        public GemClientFunction(SecsGemClient kernel)
        {
            _kernel = kernel;
        }

        /// <summary>
        /// Send Separate.req and disconnect immediately
        /// </summary>
        public Task Separate()
        {
            return _kernel.Disconnect();
        }

        public async Task<bool> S1F13EstablishCommunicationsRequest(CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(1, 13, L(), ct);

            var ack = msg.SecsItem[0].FirstValue<byte>();
            if (ack == 1)
            {
                await _kernel.ReportAsync(new SecsGemException("The equipment refused to establish communication"));
                return false;
            }
            else
            {
                _kernel.Device.Set(msg.SecsItem[1]);
                await _kernel.State.EstablishAsync();
                return true;
            }
        }

        /// <summary>
        /// S1F1 Ask if the equipment is online, also corrects State.EquipmentOnline if it is not up to date
        /// </summary>
        public async Task<bool> S1F1AreYouOnline(CancellationToken ct = default)
        {
            try
            {
                await _kernel.SendAsync(1, 1, null, ct);
            }
            catch (SecsGemTransactionException)
            {
                return false;
            }

            await _kernel.State.SetOnlineAsync(true);
            return true;
        }

        public async Task S1F15RequestOffLine(CancellationToken ct = default)
        {
            await _kernel.SendAsync(1, 15, null, ct);

            await _kernel.State.SetOnlineAsync(false);
        }

        public async Task<bool> S1F17RequestOnline(CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(1, 17, null, ct);
            var ack = msg.SecsItem.FirstValue<byte>() != 1;

            await _kernel.State.SetOnlineAsync(ack);

            return ack;
        }

        public async Task<IEnumerable<StatusVariable>> S1F11StatusVariableNamelistRequest(IEnumerable<SecsId> ids = null, CancellationToken ct = default)
        {
            ids ??= Array.Empty<SecsId>();

            var msg = await _kernel.SendAsync(1, 11, L(ids.Select(x => x.ToItem()).ToArray()), ct);

            List<StatusVariable> svs = new();
            for (var i = 0; i < msg.SecsItem.Count; i++)
            {
                svs.Add(new StatusVariable
                {
                    Id = msg.SecsItem[i][0].ToId(),
                    Name = msg.SecsItem[i][1].ToText(),
                    Unit = msg.SecsItem[i][2].ToText(),
                });
            }

            return svs;
        }

        public async Task<Dictionary<SecsId, object>> S1F3SelectedEquipmentStatusRequest(IEnumerable<SecsId> ids, CancellationToken ct = default)
        {
            // The reply has no id, so ask for the names first when everything is requested
            var requested = ids.ToList();
            if (requested.Count == 0) requested = (await S1F11StatusVariableNamelistRequest(null, ct)).Select(x => x.Id).ToList();

            var msg = await _kernel.SendAsync(1, 3, L(requested.Select(x => x.ToItem()).ToArray()), ct);

            Dictionary<SecsId, object> values = new();
            for (var i = 0; i < msg.SecsItem.Count; i++)
            {
                values[requested[i]] = msg.SecsItem[i].ToValue();
            }

            return values;
        }

        public async Task<IEnumerable<DataVariable>> S1F21DataVariableNamelistRequest(IEnumerable<SecsId> ids = null, CancellationToken ct = default)
        {
            if (ids == null) ids = Array.Empty<SecsId>();

            var msg = await _kernel.SendAsync(1, 21, L(ids.Select(x => x.ToItem()).ToArray()), ct);

            List<DataVariable> dvs = new();
            for (var i = 0; i < msg.SecsItem.Count; i++)
            {
                dvs.Add(new DataVariable
                {
                    Id = msg.SecsItem[i][0].ToId(),
                    Name = msg.SecsItem[i][1].ToText(),
                    Unit = msg.SecsItem[i][2].ToText(),
                });
            }

            return dvs;
        }

        public async Task<SECS_RESPONSE.EAC> S2F15NewEquipmentConstantSend(IEnumerable<EquipmentConstant> ecs, CancellationToken ct = default)
        {
            if (!ecs.Any()) return 0;

            var msg = await _kernel.SendAsync(2, 15, L(
                ecs.Select(ec => L(
                    ec.Id.ToItem(),
                    ec.Value.ToItem()
                )).ToArray()
            ), ct);

            return (SECS_RESPONSE.EAC)msg.SecsItem.FirstValue<byte>();
        }

        public async Task<IEnumerable<EquipmentConstant>> S2F29EquipmentConstantNamelistRequest(IEnumerable<SecsId> ids = null, CancellationToken ct = default)
        {
            if (ids == null) ids = Array.Empty<SecsId>();

            var msg = await _kernel.SendAsync(2, 29, L(ids.Select(x => x.ToItem()).ToArray()), ct);

            List<EquipmentConstant> svs = new();
            for (var i = 0; i < msg.SecsItem.Count; i++)
            {
                svs.Add(new EquipmentConstant
                {
                    Id = msg.SecsItem[i][0].ToId(),
                    Name = msg.SecsItem[i][1].ToText(),
                    Min = msg.SecsItem[i][2].ToValue(),
                    Max = msg.SecsItem[i][3].ToValue(),
                    Default = msg.SecsItem[i][4].ToValue(),
                    Unit = msg.SecsItem[i][5].ToText(),
                });
            }

            return svs;
        }

        public async Task<Dictionary<SecsId, object>> S2F13EquipmentConstantRequest(IEnumerable<SecsId> ids = null, CancellationToken ct = default)
        {
            // The reply has no id, so ask for the names first when everything is requested
            var requested = ids?.ToList() ?? new();
            if (requested.Count == 0) requested = (await S2F29EquipmentConstantNamelistRequest(null, ct)).Select(x => x.Id).ToList();

            var msg = await _kernel.SendAsync(2, 13, L(requested.Select(x => x.ToItem()).ToArray()), ct);

            Dictionary<SecsId, object> values = new();
            for (var i = 0; i < msg.SecsItem.Count; i++)
            {
                // Unknown ids are returned as an empty list
                if (msg.SecsItem[i].Format == SecsFormat.List) continue;
                values[requested[i]] = msg.SecsItem[i].ToValue();
            }

            return values;
        }

        public async Task<IEnumerable<CollectionEvent>> S1F23CollectionEventNamelistRequest(IEnumerable<SecsId> ids = null, CancellationToken ct = default)
        {
            if (ids == null) ids = Array.Empty<SecsId>();

            var msg = await _kernel.SendAsync(1, 23, L(ids.Select(x => x.ToItem()).ToArray()), ct);

            List<CollectionEvent> dvs = new();
            for (var i = 0; i < msg.SecsItem.Count; i++)
            {
                dvs.Add(new CollectionEvent
                {
                    Id = msg.SecsItem[i][0].ToId(),
                    Name = msg.SecsItem[i][1].ToText(),
                    CollectionReports = new()
                    {
                        new CollectionReport
                        {
                            Variables = msg.SecsItem[i][2]
                                .Items
                                .Select(x => new Variable { Id = x.ToId() })
                                .ToList()
                        }
                    }
                });
            }

            return dvs;
        }

        /// <summary>
        /// S2F33 Define reports. They are remembered, so ISecsGemHost.EventReceived gets the ids of the variables.
        /// </summary>
        public async Task<SECS_RESPONSE.DRACK> S2F33DefineReport(uint dataId, IEnumerable<CollectionReport> report, CancellationToken ct = default)
        {
            var reports = report.ToList();
            var msg = await _kernel.SendAsync(2, 33, L(
                U4(dataId),
                L(
                    reports
                        .Select(
                            x => L(
                                x.Id.ToItem(),
                                L(
                                    x.Variables.Select(dv => dv.Id.ToItem()).ToArray()
                                )
                            )
                        )
                        .ToArray()
                )
            ), ct);

            var ack = (SECS_RESPONSE.DRACK)msg.SecsItem.FirstValue<byte>();
            if (ack == SECS_RESPONSE.DRACK.Ok)
            {
                // None means that all of them are deleted
                if (reports.Count == 0) _kernel.Reports.Clear();
                Remember(reports);
            }
            return ack;
        }

        public async Task<SECS_RESPONSE.LRACK> S2F35LinkEventReport(uint dataId, IEnumerable<CollectionEvent> ces, CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(2, 35, L(
                U4(dataId),
                L(
                    ces
                        .Select(
                            x => L(
                                x.Id.ToItem(),
                                L(
                                    x.CollectionReports.Select(report => report.Id.ToItem()).ToArray()
                                )
                            )
                        )
                        .ToArray()
                )
            ), ct);

            var ack = (SECS_RESPONSE.LRACK)msg.SecsItem.FirstValue<byte>();
            return ack;
        }

        public async Task<IEnumerable<CollectionEvent>> S2F55RequestEventReportLinks(IEnumerable<SecsId> ids = null, CancellationToken ct = default)
        {
            if (ids == null) ids = Array.Empty<SecsId>();

            var msg = await _kernel.SendAsync(2, 55, L(
                ids.Select(x => x.ToItem()).ToArray()
            ), ct);

            var res = msg.SecsItem.Items.Select(x => new CollectionEvent
            {
                Id = x[0].ToId(),
                Name = x[1].ToText(),
                CollectionReports = x[2].Items
                    .Select(report => new CollectionReport { Id = report.ToId() })
                    .ToList(),
            }).ToList();

            return res;
        }

        public async Task<bool> S2F37EnableDisableEventReport(bool active, IEnumerable<SecsId> ids, CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(2, 37, L(
                Boolean(active),
                L(
                    ids
                        .Select(id => id.ToItem())
                        .ToArray()
                )
            ), ct);

            var ack = msg.SecsItem.FirstValue<byte>() == 0;
            return ack;
        }

        public async Task<IEnumerable<SecsId>> S2F57RequestEnabledEvents(CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(2, 57, null, ct);

            var res = msg.SecsItem.Items.Select(x => x.ToId()).ToList();
            return res;
        }

        public async Task<IEnumerable<SecsId>> S2F51RequestReportIdentifiers(CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(2, 51, null, ct);

            var res = msg.SecsItem.Items.Select(x => x.ToId()).ToList();
            return res;
        }

        private void Remember(List<CollectionReport> reports)
        {
            foreach (var x in reports)
            {
                if (x.Variables.Count == 0) _kernel.Reports.TryRemove(x.Id, out _);
                else _kernel.Reports[x.Id] = x.Variables.Select(y => y.Id).ToArray();
            }
        }

        /// <summary>
        /// S2F53 Ask for the definitions of reports, all of them without ids. They are remembered as with S2F33DefineReport,
        /// use it if the equipment already has reports that this client did not define.
        /// </summary>
        public async Task<IEnumerable<CollectionReport>> S2F53RequestReportDefinitions(IEnumerable<SecsId> ids = null, CancellationToken ct = default)
        {
            if (ids == null) ids = Array.Empty<SecsId>();

            var msg = await _kernel.SendAsync(2, 53, L(
                ids.Select(x => x.ToItem()).ToArray()
            ), ct);

            var res = msg.SecsItem.Items.Select(x => new CollectionReport
            {
                Id = x[0].ToId(),
                Variables = x[1]
                    .Items
                    .Select(dv => new Variable { Id = dv.ToId() })
                    .ToList()
            }).ToList();
            Remember(res);

            return res;
        }

        // CPVAL is the one value that can not be a float
        private static Item ToParameter(object value)
        {
            return value is float or double ? A(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)) : value.ToItem();
        }

        /// <returns>Code, and the parameters that are wrong if the equipment names them</returns>
        public async Task<CommandResult> S2F41HostCommandSend(string name, Dictionary<string, object> param, CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(2, 41, L(
                A(name),
                L(
                    param.Select(x => L(
                        A(x.Key),
                        ToParameter(x.Value)
                    )).ToArray()
                )
            ), ct);

            return new CommandResult(
                (SECS_RESPONSE.HCACK)msg.SecsItem[0].FirstValue<byte>(),
                // Some equipment leaves the list out
                msg.SecsItem.Count < 2 ? Array.Empty<(string, SECS_RESPONSE.CPACK)>() : msg.SecsItem[1].Items
                    .Select(x => (x[0].ToText(), (SECS_RESPONSE.CPACK)x[1].FirstValue<byte>()))
                    .ToArray()
            );
        }

        public async Task<string> S2F17DateAndTimeRequest(CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(2, 17, null, ct);

            return msg.SecsItem.ToText();
        }

        public async Task<bool> S2F31DateAndTimeSetRequest(DateTime time, CancellationToken ct = default)
        {
            return await S2F31DateAndTimeSetRequest(time.ToSecsTime(_kernel._option.TimeFormat), ct);
        }

        public async Task<bool> S2F31DateAndTimeSetRequest(string time, CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(2, 31, A(time), ct);

            var ack = msg.SecsItem.FirstValue<byte>() == 0;
            return ack;
        }

        /// <returns>If accepted</returns>
        public async Task<bool> S5F3EnableDisableAlarmSend(SecsId id, bool active, CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(5, 3, L(
                B((byte)(active ? 128 : 0)),
                id.ToItem()
            ), ct);

            return msg.SecsItem.FirstValue<byte>() == 0;
        }

        /// <summary>
        /// S5F5 List alarms, the reply does not tell which ones are enabled so S5F7 is sent as well
        /// </summary>
        public async Task<IEnumerable<Alarm>> S5F5ListAlarmsRequest(IEnumerable<SecsId> ids = null, CancellationToken ct = default)
        {
            if (ids == null) ids = Array.Empty<SecsId>();

            var msg = await _kernel.SendAsync(5, 5, SecsId.ToItem(ids), ct);
            var enabled = (await S5F7ListEnabledAlarmRequest(ct)).Select(x => x.Id).ToHashSet();

            return ToAlarms(msg, x => enabled.Contains(x));
        }

        public async Task<IEnumerable<Alarm>> S5F7ListEnabledAlarmRequest(CancellationToken ct = default)
        {
            return ToAlarms(await _kernel.SendAsync(5, 7, null, ct), _ => true);
        }

        private static List<Alarm> ToAlarms(SecsMessage message, Func<SecsId, bool> isEnabled)
        {
            return message.SecsItem.Items.Select(x => new Alarm
            {
                Id = x[1].ToId(),
                Enabled = isEnabled(x[1].ToId()),
                Active = x[0].FirstValue<byte>() >= 128,
                Code = (byte)(x[0].FirstValue<byte>() & 0x7F),
                Description = x[2].ToText(),
            }).ToList();
        }

        public async Task<SECS_RESPONSE.PPGNT> S7F1ProcessProgramLoadInquire(string id, uint length, CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(7, 1, L(
                A(id),
                U4(length)
            ), ct);

            var ack = (SECS_RESPONSE.PPGNT)msg.SecsItem.FirstValue<byte>();
            return ack;
        }

        public async Task<SECS_RESPONSE.ACKC7> S7F3ProcessProgramSend(string id, byte[] body, CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(7, 3, L(
                A(id),
                B(body)
            ), ct);

            var ack = (SECS_RESPONSE.ACKC7)msg.SecsItem.FirstValue<byte>();
            return ack;
        }

        /// <returns>Null if the equipment does not have it</returns>
        public async Task<ProcessProgram> S7F5ProcessProgramRequest(string id, CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(7, 5, A(id), ct);
            if (msg.SecsItem.Count == 0) return null;

            var pp = new ProcessProgram
            {
                Id = msg.SecsItem[0].ToText(),
                Body = msg.SecsItem[1].ToBytes(),
            };

            return pp;
        }

        public async Task<IEnumerable<string>> S7F19CurrentProcessProgramDirRequest(CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(7, 19, null, ct);

            var ppids = msg.SecsItem.Items.Select(x => x.ToText()).ToList();
            return ppids;
        }

        public async Task<SECS_RESPONSE.ACKC7> S7F17DeleteProcessProgramSend(IEnumerable<string> ids = null, CancellationToken ct = default)
        {
            if (ids == null) ids = Array.Empty<string>();

            var msg = await _kernel.SendAsync(7, 17, L(ids.Select(x => A(x)).ToArray()), ct);

            var ack = (SECS_RESPONSE.ACKC7)msg.SecsItem.FirstValue<byte>();
            return ack;
        }

        /// <summary>
        /// S2F23 Sample status variables periodically, they arrive in ISecsGemHost.TraceReceived. samples = 0 stops the trace.
        /// </summary>
        public async Task<SECS_RESPONSE.TIAACK> S2F23TraceInitializeSend(SecsId traceId, TimeSpan period, uint samples, uint groupSize, IEnumerable<SecsId> ids, CancellationToken ct = default)
        {
            var reply = await _kernel.SendAsync(2, 23, L(
                traceId.ToItem(),
                A($"{(int)period.TotalHours:00}{period:mmssff}"),
                U4(samples),
                U4(groupSize),
                L(ids.Select(x => x.ToItem()).ToArray())
            ), ct);
            return (SECS_RESPONSE.TIAACK)reply.SecsItem.FirstValue<byte>();
        }

        /// <summary>
        /// S2F43 Select the streams (5 and 6) the equipment keeps while there is no connection, every function of a stream if it has none. Empty turns it off.
        /// </summary>
        public async Task<SpoolingResult> S2F43ResetSpooling(Dictionary<byte, byte[]> streams, CancellationToken ct = default)
        {
            var reply = await _kernel.SendAsync(2, 43, L(streams.Select(x => L(U1(x.Key), L(x.Value.Select(y => U1(y)).ToArray()))).ToArray()), ct);
            return new SpoolingResult
            {
                Accepted = reply.SecsItem[0].FirstValue<byte>() == 0,
                Rejected = reply.SecsItem[1].Items
                    .Select(x => ((byte)x[0].ToULongs().Single(), (SECS_RESPONSE.STRACK)x[1].FirstValue<byte>(), x[2].Items.Select(y => (byte)y.ToULongs().Single()).ToArray()))
                    .ToList()
            };
        }

        /// <summary>
        /// S6F23 Ask for the messages the equipment kept, or drop them
        /// </summary>
        public async Task<SECS_RESPONSE.RSDA> S6F23RequestSpooledData(bool purge = false, CancellationToken ct = default)
        {
            var reply = await _kernel.SendAsync(6, 23, U1((byte)(purge ? 1 : 0)), ct);
            return (SECS_RESPONSE.RSDA)reply.SecsItem.FirstValue<byte>();
        }

        public async Task<SECS_RESPONSE.ACKC10> S10F3TerminalDisplaySingle(byte id, string text, CancellationToken ct = default)
        {
            var reply = await _kernel.SendAsync(10, 3, L(
                B(id),
                A(text)
            ), ct);

            var code = reply.SecsItem.FirstValue<byte>();
            return (SECS_RESPONSE.ACKC10)code;
        }

        public async Task<SECS_RESPONSE.ACKC10> S10F5TerminalDisplayMultiBlock(byte id, IEnumerable<string> texts, CancellationToken ct = default)
        {
            var reply = await _kernel.SendAsync(10, 5, L(
                B(id),
                L(texts.Select(text => A(text)))
            ), ct);

            var code = reply.SecsItem.FirstValue<byte>();
            return (SECS_RESPONSE.ACKC10)code;
        }

        public async Task<SECS_RESPONSE.ACKC10> S10F9Broadcast(string text, CancellationToken ct = default)
        {
            var reply = await _kernel.SendAsync(10, 9, L(
                A(text)
            ), ct);

            var code = reply.SecsItem.FirstValue<byte>();
            return (SECS_RESPONSE.ACKC10)code;
        }

        public Task<SecsMessage> Send(SecsMessage message, CancellationToken ct = default)
        {
            return _kernel.SendAsync(message, ct);
        }
    }
}