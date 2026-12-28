using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State.Client;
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
            var msg = await _kernel.SendAsync(1, 13, null, ct);

            var ack = msg.SecsItem[0].FirstValue<byte>();
            if (ack == 1)
            {
                await _kernel.Emit(new SecsGemErrorEvent
                {
                    Message = "Server rejected communication online Contextuest",
                });
                return false;
            }
            else
            {
                if (_kernel.State.IsExact(GemClientStateModel.Selected))
                {
                    await _kernel.State.TriggerAsync(GemClientStateTrigger.EstablishCommunication, true);
                }
                _kernel.Device.Model = msg.SecsItem[1][0].GetString();
                _kernel.Device.Revision = msg.SecsItem[1][1].GetString();
                return true;
            }
        }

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

            return true;
        }

        public async Task S1F15RequestOffLine(CancellationToken ct = default)
        {
            await _kernel.SendAsync(1, 15, null, ct);

            await _kernel.State.TriggerAsync(GemClientStateTrigger.GoOffline, true);
        }

        public async Task<bool> S1F17RequestOnline(CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(1, 17, null, ct);
            var ack = msg.SecsItem.FirstValue<byte>() != 1;

            if (ack && !_kernel.State.IsExact(GemClientStateModel.ControlOnline))
            {
                await _kernel.State.TriggerAsync(GemClientStateTrigger.GoOnline, true);
            }

            return ack;
        }

        public async Task<IEnumerable<StatusVariable>> S1F11StatusVariableNamelistRequest(IEnumerable<uint> ids = null, CancellationToken ct = default)
        {
            ids ??= Array.Empty<uint>();

            var msg = await _kernel.SendAsync(1, 11, L(ids.Select(x => U4(x)).ToArray()), ct);

            List<StatusVariable> svs = new();
            for (var i = 0; i < msg.SecsItem.Count; i++)
            {
                svs.Add(new StatusVariable
                {
                    Id = msg.SecsItem[i][0].FirstValue<uint>(),
                    Name = msg.SecsItem[i][1].GetString(),
                    Unit = msg.SecsItem[i][2].GetString(),
                });
            }

            return svs;
        }

        public async Task<Dictionary<uint, string>> S1F3SelectedEquipmentStatusRequest(IEnumerable<uint> ids, CancellationToken ct = default)
        {
            // The reply has no id, so ask for the names first when everything is requested
            var requested = ids.ToList();
            if (requested.Count == 0) requested = (await S1F11StatusVariableNamelistRequest(null, ct)).Select(x => x.Id).ToList();

            var msg = await _kernel.SendAsync(1, 3, L(requested.Select(x => U4(x)).ToArray()), ct);

            Dictionary<uint, string> values = new();
            for (var i = 0; i < msg.SecsItem.Count; i++)
            {
                values[requested[i]] = msg.SecsItem[i].GetString();
            }

            return values;
        }

        public async Task<IEnumerable<DataVariable>> S1F21DataVariableNamelistRequest(IEnumerable<string> ids = null, CancellationToken ct = default)
        {
            if (ids == null) ids = Array.Empty<string>();

            var msg = await _kernel.SendAsync(1, 21, L(ids.Select(x => A(x)).ToArray()), ct);

            List<DataVariable> dvs = new();
            for (var i = 0; i < msg.SecsItem.Count; i++)
            {
                dvs.Add(new DataVariable
                {
                    Id = msg.SecsItem[i][0].GetString(),
                    Description = msg.SecsItem[i][1].GetString(),
                    Unit = msg.SecsItem[i][2].GetString(),
                });
            }

            return dvs;
        }

        public async Task<SECS_RESPONSE.EAC> S2F15NewEquipmentConstantSend(IEnumerable<EquipmentConstant> ecs, CancellationToken ct = default)
        {
            if (!ecs.Any()) return 0;

            var msg = await _kernel.SendAsync(2, 15, L(
                ecs.Select(ec => L(
                    U4(ec.Id),
                    A(ec.Value.ToString())
                )).ToArray()
            ), ct);

            return (SECS_RESPONSE.EAC)msg.SecsItem.FirstValue<byte>();
        }

        public async Task<IEnumerable<EquipmentConstant>> S2F29EquipmentConstantNamelistRequest(IEnumerable<uint> ids = null, CancellationToken ct = default)
        {
            if (ids == null) ids = Array.Empty<uint>();

            var msg = await _kernel.SendAsync(2, 29, L(ids.Select(x => U4(x)).ToArray()), ct);

            List<EquipmentConstant> svs = new();
            for (var i = 0; i < msg.SecsItem.Count; i++)
            {
                svs.Add(new EquipmentConstant
                {
                    Id = msg.SecsItem[i][0].FirstValue<uint>(),
                    Name = msg.SecsItem[i][1].GetString(),
                    Min = int.Parse(msg.SecsItem[i][2].GetString()),
                    Max = int.Parse(msg.SecsItem[i][3].GetString()),
                    Default = int.Parse(msg.SecsItem[i][4].GetString()),
                    Unit = msg.SecsItem[i][5].GetString(),
                });
            }

            return svs;
        }

        public async Task<Dictionary<uint, int>> S2F13EquipmentConstantRequest(IEnumerable<uint> ids = null, CancellationToken ct = default)
        {
            // The reply has no id, so ask for the names first when everything is requested
            var requested = ids?.ToList() ?? new();
            if (requested.Count == 0) requested = (await S2F29EquipmentConstantNamelistRequest(null, ct)).Select(x => x.Id).ToList();

            var msg = await _kernel.SendAsync(2, 13, L(requested.Select(x => U4(x)).ToArray()), ct);

            Dictionary<uint, int> values = new();
            for (var i = 0; i < msg.SecsItem.Count; i++)
            {
                // Unknown ids are returned as an empty list
                if (msg.SecsItem[i].Format == SecsFormat.List) continue;
                values[requested[i]] = int.Parse(msg.SecsItem[i].GetString());
            }

            return values;
        }

        public async Task<IEnumerable<CollectionEvent>> S1F23CollectionEventNamelistRequest(IEnumerable<uint> ids = null, CancellationToken ct = default)
        {
            if (ids == null) ids = Array.Empty<uint>();

            var msg = await _kernel.SendAsync(1, 23, L(ids.Select(x => U4(x)).ToArray()), ct);

            List<CollectionEvent> dvs = new();
            for (var i = 0; i < msg.SecsItem.Count; i++)
            {
                dvs.Add(new CollectionEvent
                {
                    Id = msg.SecsItem[i][0].FirstValue<uint>(),
                    Name = msg.SecsItem[i][1].GetString(),
                    CollectionReports = new()
                    {
                        new CollectionReport
                        {
                            DataVariables = msg.SecsItem[i][2]
                                .Items
                                .Select(x => new DataVariable { Id = x.GetString() })
                                .ToList()
                        }
                    }
                });
            }

            return dvs;
        }

        public async Task<SECS_RESPONSE.DRACK> S2F33DefineReport(uint dataId, IEnumerable<CollectionReport> report, CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(2, 33, L(
                U4(dataId),
                L(
                    report
                        .Select(
                            x => L(
                                U4(x.Id),
                                L(
                                    x.DataVariables.Select(dv => A(dv.Id)).ToArray()
                                )
                            )
                        )
                        .ToArray()
                )
            ), ct);

            var ack = (SECS_RESPONSE.DRACK)msg.SecsItem.FirstValue<byte>();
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
                                U4(x.Id),
                                L(
                                    x.CollectionReports.Select(report => U4(report.Id)).ToArray()
                                )
                            )
                        )
                        .ToArray()
                )
            ), ct);

            var ack = (SECS_RESPONSE.LRACK)msg.SecsItem.FirstValue<byte>();
            return ack;
        }

        public async Task<IEnumerable<CollectionEvent>> S2F55RequestEventReportLinks(IEnumerable<uint> ids = null, CancellationToken ct = default)
        {
            if (ids == null) ids = Array.Empty<uint>();

            var msg = await _kernel.SendAsync(2, 55, L(
                ids.Select(x => U4(x)).ToArray()
            ), ct);

            var res = msg.SecsItem.Items.Select(x => new CollectionEvent
            {
                Id = x[0].FirstValue<uint>(),
                Name = x[1].GetString(),
                CollectionReports = x[2].Items
                    .Select(report => new CollectionReport { Id = report.FirstValue<uint>() })
                    .ToList(),
            }).ToList();

            return res;
        }

        public async Task<bool> S2F37EnableDisableEventReport(bool active, IEnumerable<uint> ids, CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(2, 37, L(
                Boolean(active),
                L(
                    ids
                        .Select(id => U4(id))
                        .ToArray()
                )
            ), ct);

            var ack = msg.SecsItem.FirstValue<byte>() == 0;
            return ack;
        }

        public async Task<IEnumerable<uint>> S2F57RequestEnabledEvents(CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(2, 57, null, ct);

            var res = msg.SecsItem.Items.Select(x => x.FirstValue<uint>()).ToList();
            return res;
        }

        public async Task<IEnumerable<uint>> S2F51RequestReportIdentifiers(CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(2, 51, null, ct);

            var res = msg.SecsItem.Items.Select(x => x.FirstValue<uint>()).ToList();
            return res;
        }

        public async Task<IEnumerable<CollectionReport>> S2F53RequestReportDefinitions(IEnumerable<uint> ids = null, CancellationToken ct = default)
        {
            if (ids == null) ids = Array.Empty<uint>();

            var msg = await _kernel.SendAsync(2, 53, L(
                ids.Select(x => U4(x)).ToArray()
            ), ct);

            var res = msg.SecsItem.Items.Select(x => new CollectionReport
            {
                Id = x[0].FirstValue<uint>(),
                DataVariables = x[1]
                    .Items
                    .Select(dv => new DataVariable { Id = dv.GetString() })
                    .ToList()
            }).ToList();

            return res;
        }

        public async Task<SECS_RESPONSE.HCACK> S2F41HostCommandSend(string name, Dictionary<string, string> param, CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(2, 41, L(
                A(name),
                L(
                    param.Select(x => L(
                        A(x.Key),
                        A(x.Value)
                    )).ToArray()
                )
            ), ct);

            var ack = (SECS_RESPONSE.HCACK)msg.SecsItem[0].FirstValue<byte>();
            return ack;
        }

        public async Task<string> S2F17DateAndTimeRequest(CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(2, 17, null, ct);

            return msg.SecsItem.GetString();
        }

        public async Task<bool> S2F31DateAndTimeSetRequest(DateTime time, CancellationToken ct = default)
        {
            return await S2F31DateAndTimeSetRequest(time.ToString("o"), ct);
        }

        public async Task<bool> S2F31DateAndTimeSetRequest(string time, CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(2, 31, A(time), ct);

            var ack = msg.SecsItem.FirstValue<byte>() == 0;
            return ack;
        }

        public async Task S5F3EnableDisableAlarmSend(uint id, bool active, CancellationToken ct = default)
        {
            await _kernel.SendAsync(5, 3, L(
                B((byte)(active ? 128 : 0)),
                U4(id)
            ), ct);
        }

        public async Task<IEnumerable<Alarm>> S5F5ListAlarmsRequest(IEnumerable<uint> ids = null, CancellationToken ct = default)
        {
            if (ids == null) ids = Array.Empty<uint>();

            var msg = await _kernel.SendAsync(5, 5, U4(ids.ToArray()), ct);

            var alarms = msg.SecsItem.Items.Select(x => new Alarm
            {
                Id = x[1].FirstValue<uint>(),
                Enabled = x[0].FirstValue<byte>() >= 128,
                Description = x[2].GetString(),
            });

            return alarms;
        }

        public async Task<IEnumerable<Alarm>> S5F7ListEnabledAlarmRequest(CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(5, 7, null, ct);

            var alarms = msg.SecsItem.Items.Select(x => new Alarm
            {
                Id = x[1].FirstValue<uint>(),
                Enabled = x[0].FirstValue<byte>() >= 128,
                Description = x[2].GetString(),
            });

            return alarms;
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

        public async Task<ProcessProgram> S7F5ProcessProgramRequest(string id, CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(7, 5, A(id), ct);

            var pp = new ProcessProgram
            {
                Id = msg.SecsItem[0].GetString(),
                Body = msg.SecsItem[1].GetMemory<byte>().ToArray(),
            };

            return pp;
        }

        public async Task<IEnumerable<string>> S7F19CurrentProcessProgramDirRequest(CancellationToken ct = default)
        {
            var msg = await _kernel.SendAsync(7, 19, null, ct);

            var ppids = msg.SecsItem.Items.Select(x => x.GetString()).ToList();
            return ppids;
        }

        public async Task<SECS_RESPONSE.ACKC7> S7F17DeleteProcessProgramSend(IEnumerable<string> ids = null, CancellationToken ct = default)
        {
            if (ids == null) ids = Array.Empty<string>();

            var msg = await _kernel.SendAsync(7, 17, L(ids.Select(x => A(x)).ToArray()), ct);

            var ack = (SECS_RESPONSE.ACKC7)msg.SecsItem.FirstValue<byte>();
            return ack;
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