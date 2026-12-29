using static SecsGem.NetCore.SecsValue;
using Secs4Net;
using SecsGem.NetCore.Test.Helper;
using System.Net;
using System.Net.Sockets;

namespace SecsGem.NetCore.Test.Test
{
    /// <summary>
    /// What GEM requires around the messages: control states, standard events, storage, spooling, traces and stream 9
    /// </summary>
    [NonParallelizable]
    [TestFixture("sqlite")]
    [TestFixture("memory")]
    public class GemTest(string storage)
    {
        private const uint Ids = 900000;

        private IPEndPoint _target;

        private string _path;

        // Outlives the servers of one test, like the file
        private MemoryStorage _memory;

        private SecsGemServer _server;

        private FailingStorage _storage;

        private SecsGemClient _client;

        private FakeEquipment _equipment;

        private Proxy<ISecsGemHost> _host;

        private readonly List<string> _received = new();

        private readonly List<string> _applied = new();

        [SetUp]
        public async Task Setup()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            _target = (IPEndPoint)listener.LocalEndpoint;
            listener.Stop();
            _path = Path.Combine(Path.GetTempPath(), $"secsgem-{Guid.NewGuid():N}.db");
            _memory = new();
            _received.Clear();
            _applied.Clear();
            await StartServer();
            await StartClient();
        }

        [TearDown]
        public async Task TearDown()
        {
            await _client.DisposeAsync();
            await _server.DisposeAsync();
            foreach (var x in new[] { "", "-wal", "-shm" }) File.Delete(_path + x);
        }

        private ISecsGemStorage OpenStorage() => storage == "memory" ? _memory : new SqliteStorage(_path);

        /// <param name="standards">Add all standard items with the ids from Ids</param>
        private async Task StartServer(Action<SecsGemOption> configure = null, Action<SecsGemServerFeature> init = null, Action<SecsGemServer> created = null, bool standards = true)
        {
            var option = new SecsGemOption { Target = _target, Storage = _storage = new FailingStorage(OpenStorage()) };
            configure?.Invoke(option);
            _equipment = new FakeEquipment
            {
                OnApply = constants => _applied.AddRange(constants.Select(x => $"{x.Id}={x.Value}"))
            };
            var server = _server = new SecsGemServer(option, _equipment);
            _equipment.Server = server;
            server.Feature.Edit(f =>
            {
                if (standards) GemStandards.AddAll(f, Ids);
                f.StatusVariables.Add(new StatusVariable { Id = 1, Name = "Temp", Value = 20 });
                f.EquipmentConstants.Add(new EquipmentConstant { Id = 2, Name = "Speed", Value = 50, Min = 0, Max = 100 });
                f.DataVariables.Add(new DataVariable { Id = 3 });
                f.CollectionEvents.Add(new CollectionEvent { Id = 10, Name = "Started" });
                f.Alarms.Add(new Alarm { Id = 7, Description = "Hot" });
                init?.Invoke(f);
            });
            created?.Invoke(server);
            await server.StartAsync();
        }

        private async Task StartClient(bool online = true)
        {
            _host = Proxy<ISecsGemHost>.Create(null);
            _client = new(new SecsGemOption { Target = _target, T3 = 3000 }, _host.Self);
            void Add(string text)
            {
                lock (_received) _received.Add(text.Trim());
            }
            _host.Target = new FakeHost
            {
                OnEvent = x => Add($"event {x.Id} {string.Join(",", x.Reports.SelectMany(y => y.Variables).Select(y => y.Value))}"),
                OnAlarm = x => Add($"alarm {x.Id} {x.Active}"),
                OnTrace = x => Add($"trace {x.Id} {x.Sample} {string.Join(",", x.Values)}"),
            };
            await _client.ConnectAsync();
            await _client.State.WaitForConnection(GemConnectionState.Communicating, 3000);
            if (online) Assert.That(await _client.Function.S1F17RequestOnline());
        }

        private async Task Restart(Action<SecsGemServerFeature> init = null, bool standards = true)
        {
            await _client.DisposeAsync();
            await _server.DisposeAsync();
            _received.Clear();
            _applied.Clear();
            await StartServer(init: init, standards: standards);
            await StartClient();
        }

        /// <summary>
        /// Wait until the last one arrived, then compare all of them
        /// </summary>
        private async Task AssertReceived(params string[] expected)
        {
            for (var i = 0; i < 100; i++)
            {
                lock (_received) if (_received.Count >= expected.Length) break;
                await Task.Delay(30);
            }
            lock (_received)
            {
                Assert.That(_received, Is.EqualTo(expected));
                _received.Clear();
            }
        }

        private async Task Subscribe(SecsId ceid, params SecsId[] ids)
        {
            var report = new CollectionReport { Id = "R" + ceid, Variables = ids.Select(x => new Variable { Id = x }).ToList() };
            if (ids.Length > 0)
            {
                Assert.That(await _client.Function.S2F33DefineReport(0, new[] { report }), Is.EqualTo(SecsAck.DRACK.Ok));
                Assert.That(await _client.Function.S2F35LinkEventReport(0, new[] { new CollectionEvent { Id = ceid, CollectionReports = new() { report.Id } } }), Is.EqualTo(SecsAck.LRACK.Ok));
            }
            Assert.That(await _client.Function.S2F37EnableDisableEventReport(true, new[] { ceid }));
        }

        private static SecsId Id(GemVariable x) => Ids + (uint)x;

        private static SecsId Id(GemEvent x) => Ids + (uint)x;

        private async Task<SecsValue> Read(GemVariable x) => (await _client.Function.S1F3SelectedEquipmentStatusRequest(new[] { Id(x) }))[Id(x)];

        #region Control state

        [Test]
        public async Task Operator_Takes_Control()
        {
            foreach (var x in new[] { GemEvent.ControlOffline, GemEvent.ControlLocal, GemEvent.ControlRemote }) await Subscribe(Id(x));
            Assert.That((await Read(GemVariable.ControlState)).ToInt32(), Is.EqualTo(5));

            Assert.That(await _server.Function.GoOnlineLocal());
            await AssertReceived($"event {Id(GemEvent.ControlLocal)}");
            Assert.That((await Read(GemVariable.ControlState)).ToInt32(), Is.EqualTo(4));

            Assert.That(await _server.Function.GoOffline());
            await AssertReceived($"event {Id(GemEvent.ControlOffline)}");
            Assert.That(_server.State.Control, Is.EqualTo(GemControlState.EquipmentOffline));

            // The host can not take it back, only the operator
            Assert.That(await _client.Function.S1F17RequestOnline(), Is.False);
            Assert.That(await _server.Function.GoOnlineRemote());
            await AssertReceived($"event {Id(GemEvent.ControlRemote)}");
        }

        [Test]
        public async Task Host_Offline_And_Back_To_The_Choice_Of_The_Operator()
        {
            await _server.Function.GoOnlineLocal();
            await _client.Function.S1F15RequestOffLine();
            Assert.That(_server.State.Control, Is.EqualTo(GemControlState.HostOffline));
            Assert.That(await _client.Function.S1F17RequestOnline());
            Assert.That(_server.State.Control, Is.EqualTo(GemControlState.OnlineLocal));
        }

        [Test]
        public async Task Host_Can_Set_Up_In_Local_And_It_Is_Kept()
        {
            await _server.Function.GoOnlineLocal();
            await Subscribe(10, 1);
            await _client.Function.S5F3EnableDisableAlarmSend(7, true);
            Assert.That((await _client.Function.S2F43ResetSpooling(new() { [6] = Array.Empty<byte>() })).Accepted);
            Assert.That(await _client.Function.S10F3TerminalDisplaySingle(1, "x"), Is.EqualTo(SecsAck.ACKC10.NotAvailable));

            await Restart();
            Assert.That(_server.Feature.CollectionEvents.Single(x => x.Id == 10).Enabled);
            Assert.That(_server.Feature.CollectionEvents.Single(x => x.Id == 10).CollectionReports, Has.Count.EqualTo(1));
            Assert.That(_server.Feature.Alarms.Single().Enabled);
            Assert.That(_server.Spool.Selection, Has.Count.EqualTo(1));
        }

        [TestCase(GemControlState.EquipmentOffline)]
        [TestCase(GemControlState.HostOffline)]
        [TestCase(GemControlState.OnlineLocal)]
        [TestCase(GemControlState.OnlineRemote)]
        public async Task Initial_State(GemControlState state)
        {
            await _client.DisposeAsync();
            await _server.DisposeAsync();
            await StartServer(x => x.InitialControlState = state);
            await StartClient(false);
            await _server.State.WaitForControl(state, 3000);
        }

        [TestCase(true, GemControlState.HostOffline)]
        [TestCase(true, GemControlState.OnlineRemote)]
        [TestCase(false, GemControlState.HostOffline)]
        [TestCase(false, GemControlState.OnlineRemote)]
        public async Task Host_Can_Not_Undo_Operator_Offline_By_Reconnecting(bool connected, GemControlState initial)
        {
            await _client.DisposeAsync();
            await _server.DisposeAsync();
            await StartServer(x => x.InitialControlState = initial);
            await StartClient();
            if (connected) Assert.That(await _server.Function.GoOffline());
            await Disconnect();
            if (!connected) Assert.That(await _server.Function.GoOffline());

            await StartClient(false);
            await _server.State.WaitForControl(GemControlState.EquipmentOffline, 3000);
            Assert.That(await _client.Function.S1F17RequestOnline(), Is.False);
            await Task.Delay(200);
            Assert.That(_server.State.Control, Is.EqualTo(GemControlState.EquipmentOffline));

            // Until the operator changes it
            Assert.That(await _server.Function.GoOnlineRemote());
            await Disconnect();
            await StartClient(false);
            Assert.That(_server.State.Control, Is.EqualTo(GemControlState.OnlineRemote));
        }

        [TestCase(GemControlState.HostOffline)]
        [TestCase(GemControlState.OnlineLocal)]
        [TestCase(GemControlState.OnlineRemote)]
        public async Task Control_State_Survives_A_Lost_Connection(GemControlState state)
        {
            await _client.DisposeAsync();
            await _server.DisposeAsync();
            // The initial state is only for the start
            await StartServer(x => x.InitialControlState = GemControlState.OnlineRemote);
            await StartClient();
            if (state == GemControlState.HostOffline) await _client.Function.S1F15RequestOffLine();
            if (state == GemControlState.OnlineLocal) await _server.Function.GoOnlineLocal();
            var changes = 0;
            _equipment.OnControl = async (_, _) => changes++;

            await Disconnect();
            Assert.That(_server.State.Control, Is.EqualTo(state));
            Assert.That(_server.State.IsOnline, Is.False);
            await StartClient(false);
            await Task.Delay(300);
            Assert.That(_server.State.Control, Is.EqualTo(state));
            Assert.That(changes, Is.Zero);
            // Without S1F17
            Assert.That(await _client.Function.S1F1AreYouOnline(), Is.EqualTo(state != GemControlState.HostOffline));
        }

        [Test]
        public async Task Operator_Goes_Online_Without_A_Connection()
        {
            await _server.Function.GoOffline();
            await Disconnect();
            Assert.That(await _server.Function.GoOnlineLocal(), Is.False);
            // The host may bring it online again, and it goes online by itself with the next connection
            Assert.That(_server.State.Control, Is.EqualTo(GemControlState.HostOffline));
            await StartClient(false);
            await _server.State.WaitForControl(GemControlState.OnlineLocal, 3000);

            // Already online, so the switch works without a host
            await Disconnect();
            Assert.That(await _server.Function.GoOnlineRemote());
            Assert.That(_server.State.CanOperate, Is.False);
            await StartClient(false);
            Assert.That(_server.State.CanOperate);
        }

        [Test]
        public async Task Offline_Without_A_Connection_Is_Not_An_Error()
        {
            await Subscribe(Id(GemEvent.ControlOffline));
            await Disconnect();
            var errors = 0;
            _equipment.OnError = _ => errors++;
            Assert.That(await _server.Function.GoOffline());
            await Task.Delay(200);
            Assert.That(errors, Is.Zero);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task Operator_Offline_Wins_While_Going_Online(bool byHost, bool local)
        {
            if (local) await _server.Function.GoOnlineLocal();
            await _client.Function.S1F15RequestOffLine();
            var pressed = false;
            _equipment.OnControl = async (_, to) =>
            {
                if (to < GemControlState.OnlineLocal || pressed) return;
                pressed = true;
                Assert.That(await _server.Function.GoOffline());
            };

            var online = byHost ? await _client.Function.S1F17RequestOnline()
                : local ? await _server.Function.GoOnlineLocal() : await _server.Function.GoOnlineRemote();
            Assert.That(pressed);
            Assert.That(online, Is.False);
            Assert.That(_server.State.Control, Is.EqualTo(GemControlState.EquipmentOffline));
            Assert.That(await _client.Function.S1F17RequestOnline(), Is.False);
        }

        [Test]
        public async Task Operator_Offline_Wins_While_Waiting_For_The_Host()
        {
            await _client.Function.S1F15RequestOffLine();
            var pressed = false;
            _client.MessageReceived += x =>
            {
                if (x.S == 1 && x.F == 1) pressed = _server.Function.GoOffline().Result;
            };
            Assert.That(await _server.Function.GoOnlineRemote(), Is.False);
            Assert.That(pressed);
            Assert.That(_server.State.Control, Is.EqualTo(GemControlState.EquipmentOffline));
        }

        [TestCase("host", GemControlState.OnlineLocal)]
        [TestCase("remote", GemControlState.OnlineLocal)]
        [TestCase("local", GemControlState.OnlineRemote)]
        [TestCase("offline", GemControlState.OnlineLocal)]
        [TestCase("offline", GemControlState.OnlineRemote)]
        public async Task Last_Choice_Of_The_Operator_Wins(string first, GemControlState last)
        {
            await _client.Function.S1F15RequestOffLine();
            var pressed = false;
            _equipment.OnControl = async (_, _) =>
            {
                if (pressed) return;
                pressed = true;
                Assert.That(last == GemControlState.OnlineLocal ? await _server.Function.GoOnlineLocal() : await _server.Function.GoOnlineRemote());
            };

            var res = first switch
            {
                "host" => await _client.Function.S1F17RequestOnline(),
                "remote" => await _server.Function.GoOnlineRemote(),
                "local" => await _server.Function.GoOnlineLocal(),
                _ => await _server.Function.GoOffline()
            };
            Assert.That(pressed);
            Assert.That(_server.State.Control, Is.EqualTo(last));
            // The host only asked to be online and it is
            Assert.That(res, Is.EqualTo(first == "host"));

            // Also the next time
            await Disconnect();
            await StartClient();
            Assert.That(_server.State.Control, Is.EqualTo(last));
        }

        /// <summary>
        /// S1F23 tells the host which data variables a standard event provides
        /// </summary>
        [Test]
        public async Task Standard_Events_List_Their_Data_Variables()
        {
            var events = (await _client.Function.S1F23CollectionEventNamelistRequest(new[] { Id(GemEvent.AlarmSet), Id(GemEvent.ConstantChange), Id(GemEvent.ProcessProgramChange), Id(GemEvent.ControlLocal) }))
                .ToDictionary(x => x.Id, x => x.DataVariables);
            Assert.That(events[Id(GemEvent.AlarmSet)], Is.EqualTo(new[] { Id(GemVariable.AlarmId) }));
            Assert.That(events[Id(GemEvent.ConstantChange)], Is.EqualTo(new[] { Id(GemVariable.ConstantId), Id(GemVariable.ConstantValue) }));
            Assert.That(events[Id(GemEvent.ProcessProgramChange)], Is.EqualTo(new[] { Id(GemVariable.ProcessProgramName), Id(GemVariable.ProcessProgramStatus) }));
            Assert.That(events[Id(GemEvent.ControlLocal)], Is.Empty);
        }

        [Test]
        public async Task Process_State_And_Terminal()
        {
            await Subscribe(Id(GemEvent.ProcessStateChange), Id(GemVariable.PreviousProcessState), Id(GemVariable.ProcessState));
            await Subscribe(Id(GemEvent.MessageRecognition));
            _server.Function.SetProcessState(1);
            await AssertReceived($"event {Id(GemEvent.ProcessStateChange)} 0,1");
            _server.Function.SetProcessState(1);
            _server.Function.SetProcessState(4);
            await AssertReceived($"event {Id(GemEvent.ProcessStateChange)} 1,4");
            _server.Function.MessageRecognized();
            await AssertReceived($"event {Id(GemEvent.MessageRecognition)}");
        }

        /// <summary>
        /// The host follows the state from the events, they arrive in the order of the changes
        /// </summary>
        [Test]
        public async Task Events_Arrive_In_The_Order_Of_The_Changes()
        {
            await Subscribe(Id(GemEvent.ProcessStateChange), Id(GemVariable.PreviousProcessState), Id(GemVariable.ProcessState));
            for (byte i = 1; i <= 60; i++) _server.Function.SetProcessState(i);
            await AssertReceived(Enumerable.Range(1, 60).Select(i => $"event {Id(GemEvent.ProcessStateChange)} {i - 1},{i}").ToArray());
        }

        #endregion

        #region Standard items

        [Test]
        public async Task Alarm_And_Operator_Events()
        {
            await Subscribe(Id(GemEvent.AlarmSet), Id(GemVariable.AlarmId));
            await Subscribe(Id(GemEvent.ConstantChange), Id(GemVariable.ConstantId), Id(GemVariable.ConstantValue));
            await Subscribe(Id(GemEvent.ProcessProgramChange), Id(GemVariable.ProcessProgramName), Id(GemVariable.ProcessProgramStatus));
            await _client.Function.S5F3EnableDisableAlarmSend(7, true);

            await _server.Function.S5F1AlarmReportSend(7);
            await AssertReceived("alarm 7 True", $"event {Id(GemEvent.AlarmSet)} 7");
            Assert.That(await Read(GemVariable.AlarmsSet), Is.EqualTo(SecsValue.L(7u)));

            _server.Function.SetEquipmentConstant(2, 80);
            await AssertReceived($"event {Id(GemEvent.ConstantChange)} 2,80");
            Assert.Throws<ArgumentException>(() => _server.Function.SetEquipmentConstant(2, 101));
            _server.Function.ProcessProgramChanged(new ProcessProgram { Id = "R1" }, ProcessProgramChange.Created);
            await AssertReceived($"event {Id(GemEvent.ProcessProgramChange)} R1,1");
            Assert.That(_server.Feature.ProcessPrograms.Select(x => x.Id), Does.Contain("R1"));
            // The status has to match the list, nothing is changed or raised otherwise
            Assert.Throws<ArgumentException>(() => _server.Function.ProcessProgramChanged(new ProcessProgram { Id = "R1" }, ProcessProgramChange.Created));
            Assert.Throws<ArgumentException>(() => _server.Function.ProcessProgramChanged(new ProcessProgram { Id = "R9" }, ProcessProgramChange.Edited));
            _server.Function.ProcessProgramChanged(new ProcessProgram { Id = "R1" }, ProcessProgramChange.Deleted);
            await AssertReceived($"event {Id(GemEvent.ProcessProgramChange)} R1,3");
            Assert.That(_server.Feature.ProcessPrograms.Select(x => x.Id), Does.Not.Contain("R1"));
        }

        [Test]
        public async Task Alarms_At_The_Same_Time_Keep_Their_Own_Id()
        {
            _server.Feature.Edit(f => f.Alarms.Add(new Alarm { Id = 8 }));
            await Subscribe(Id(GemEvent.AlarmSet), Id(GemVariable.AlarmId), 1);
            // Both are waiting for the equipment at once
            _equipment.OnRead = _ => Thread.Sleep(200);
            await Task.WhenAll(_server.Function.S5F1AlarmReportSend(7), _server.Function.S5F1AlarmReportSend(8));
            lock (_received) Assert.That(_received, Is.EquivalentTo(new[] { $"event {Id(GemEvent.AlarmSet)} 7,20", $"event {Id(GemEvent.AlarmSet)} 8,20" }));
        }

        [Test]
        public async Task Only_The_Standard_Items_Added_Exist()
        {
            await Restart(f =>
            {
                f.StatusVariables.Add(GemStandards.StatusVariable(GemVariable.ControlState, 5));
                f.CollectionEvents.Add(GemStandards.Event(GemEvent.ControlLocal, 20));
                f.CollectionEvents.Add(new CollectionEvent { Id = 21, Name = "Too hot" });
                f.Alarms.Add(new Alarm { Id = 8, SetEventId = 21 });
            }, standards: false);
            await Subscribe(20, 5);
            await Subscribe(21);
            await _server.Function.GoOnlineLocal();
            await AssertReceived("event 20 4");
            // Not added, so not sent: ControlRemote, AlarmSet for alarm 7. Events go out in order, so event 21 comes after them.
            await _server.Function.GoOnlineRemote();
            await _server.Function.S5F1AlarmReportSend(7);
            await _server.Function.S5F1AlarmReportSend(8);
            await AssertReceived("event 21");
            Assert.That(_server.Feature.StatusVariables.Select(x => x.Id), Is.EqualTo(new SecsId[] { 1, 5 }));
            Assert.That(_server.Feature.IdOf(GemEvent.ControlRemote).IsEmpty);
        }

        [Test]
        public async Task Equipment_Decides_The_Standard_Values()
        {
            var asked = new List<SecsId>();
            _equipment.OnRead = x =>
            {
                asked.AddRange(x.Select(y => y.Id));
                foreach (var y in x.Where(y => y.Standard == GemVariable.Model)) y.Value = "Own";
            };
            var values = await _client.Function.S1F3SelectedEquipmentStatusRequest(new SecsId[] { 1, Id(GemVariable.ControlState), Id(GemVariable.Model) });
            Assert.That(asked, Is.EqualTo(new SecsId[] { 1, Id(GemVariable.ControlState), Id(GemVariable.Model) }));
            Assert.That(values[Id(GemVariable.ControlState)].ToInt32(), Is.EqualTo(5));
            Assert.That(values[Id(GemVariable.Model)].ToText(), Is.EqualTo("Own"));
            Assert.That(_server.Function.ReadVariableValue(GemVariable.ControlState).ToInt32(), Is.EqualTo(5));
            Assert.That(_server.Function.ReadVariableValue(_server.Feature.FindVariable(1)).ToInt32(), Is.EqualTo(20));
            Assert.That(_server.Function.ReadVariableValue(_server.Feature.FindVariable(2)).ToInt32(), Is.EqualTo(50));
        }

        [Test]
        public async Task Process_Programs_And_States_Are_Reported()
        {
            var events = new List<string>();
            _equipment.OnProgram = (program, change) =>
            {
                events.Add($"{change} {program.Id}");
                if (program.Id == "CRASH") throw new Exception("Disk full");
                return program.Id == "BAD" ? SecsAck.ACKC7.MatrixOverflow : SecsAck.ACKC7.Accept;
            };
            _equipment.OnConnection = (from, to) => events.Add($"{from} > {to}");
            _equipment.OnControl = async (from, to) => events.Add($"{from} > {to}");

            foreach (var (id, code) in new[] { ("GOOD", 0), ("BAD", 3), ("CRASH", 1) })
            {
                await _client.Function.S7F1ProcessProgramLoadInquire(id, 1);
                var reply = await _client.Function.Send(new SecsMessage(7, 3) { Body = L(A(id), B(1)) });
                Assert.That(reply.Root.ToByte(), Is.EqualTo(code), id);
            }
            Assert.That(_server.Feature.ProcessPrograms.Select(x => x.Id), Is.EqualTo(new[] { "GOOD" }));
            await _client.Function.Send(new SecsMessage(7, 17) { Body = L(A("GOOD")) });

            await _client.DisposeAsync();
            await _server.State.WaitForConnection(GemConnectionState.Disconnected, 3000);
            await StartClient();
            Assert.That(events, Is.EqualTo(new[]
            {
                "Created GOOD", "Created BAD", "Created CRASH", "Deleted GOOD",
                "Communicating > Disconnected", "Disconnected > Connected", "Connected > Selected", "Selected > Communicating"
            }));
        }

        [Test]
        public async Task Failed_Command_Is_Not_Acknowledged()
        {
            _server.Feature.Edit(f => f.Commands.Add(new Command { Name = "START" }));
            string target = null;
            _equipment.OnCommand = x =>
            {
                target = x.Target;
                return x.Params.Count == 0 ? throw new Exception("Door open") : SecsAck.HCACK.Ok;
            };
            Assert.That((await _client.Function.S2F41HostCommandSend("START", new())).Code, Is.EqualTo(SecsAck.HCACK.CannotDoNow));

            var reply = await _client.Function.Send(new SecsMessage(2, 49) { Body = L(U4(0), A("chamber3"), A("START"), L(L(A("LOT"), A("1")))) });
            Assert.That(reply.Root[0].ToByte(), Is.EqualTo(0));
            Assert.That(target, Is.EqualTo("chamber3"));
        }

        [Test]
        public async Task Single_Report()
        {
            await Subscribe(10, 1, 2);
            var reply = await _client.Function.Send(new SecsMessage(6, 19) { Body = A("R10") });
            Assert.That(reply.Root.Items.Select(x => x.ToInt32()), Is.EqualTo(new[] { 20, 50 }));
        }

        #endregion

        #region Storage

        [Test]
        public async Task Host_Settings_Survive_A_Restart()
        {
            await Subscribe(10, 1, 2, 3);
            await _client.Function.S5F3EnableDisableAlarmSend(7, true);
            await _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = 2, Value = 60 } });
            await _client.Function.S2F43ResetSpooling(new() { [6] = Array.Empty<byte>() });

            await Restart();
            // The equipment is told to use the stored value
            Assert.That(_applied, Is.EqualTo(new[] { "2=60" }));
            await _server.Function.S6F11EventReportSend(10, new Dictionary<SecsId, SecsValue> { [3] = "LOT" });
            await _server.Function.S5F1AlarmReportSend(7);
            await AssertReceived("event 10 20,60,LOT", "alarm 7 True");
            Assert.That(_server.Spool.Selection, Has.Count.EqualTo(1));

            _server.Function.SetEquipmentConstant(2, 70);
            await Restart();
            Assert.That(_applied, Is.EqualTo(new[] { "2=70" }));
        }

        /// <summary>
        /// The equipment may lose power right after the reply
        /// </summary>
        [Test]
        public async Task Settings_Are_Stored_Before_The_Reply()
        {
            using var storage = OpenStorage();
            for (var i = 0; i < 50; i++)
            {
                await _client.Function.S5F3EnableDisableAlarmSend(7, i % 2 == 0);
                Assert.That(Read(storage, "alarms")[0].GetProperty("enabled").GetBoolean(), Is.EqualTo(i % 2 == 0));
                await _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = 2, Value = i } });
                Assert.That(Read(storage, "constants")[0].GetProperty("value").GetProperty("value").GetInt32(), Is.EqualTo(i));
            }

            static System.Text.Json.JsonElement Read(ISecsGemStorage storage, string key) => System.Text.Json.JsonDocument.Parse(storage.GetSetting(key)).RootElement;
        }

        [Test]
        public async Task Refused_Constants_Are_Not_Stored()
        {
            var speed = new[] { new EquipmentConstant { Id = 2, Value = 60 } };
            await _client.Function.S2F15NewEquipmentConstantSend(speed);
            _equipment.OnConstants = _ => SecsAck.EAC.Busy;
            speed[0].Value = 70;
            Assert.That(await _client.Function.S2F15NewEquipmentConstantSend(speed), Is.EqualTo(SecsAck.EAC.Busy));
            await Restart();
            Assert.That(_applied, Is.EqualTo(new[] { "2=60" }));

            // The equipment does not want the stored one anymore
            await _client.DisposeAsync();
            await _server.DisposeAsync();
            await StartServer(created: _ => _equipment.OnConstants = _ => SecsAck.EAC.Busy);
            await StartClient();
            Assert.That(_server.Feature.EquipmentConstants[0].Value.ToInt32(), Is.EqualTo(50));
        }

        /// <summary>
        /// Back to what the equipment starts with is a change too, 60 is stored
        /// </summary>
        [TestCase(true)]
        [TestCase(false)]
        public async Task Constant_Set_Back_To_Its_Start_Value(bool accepted)
        {
            var speed = new[] { new EquipmentConstant { Id = 2, Value = 60 } };
            await _client.Function.S2F15NewEquipmentConstantSend(speed);
            await _client.DisposeAsync();
            await _server.DisposeAsync();
            await StartServer(created: _ => { if (!accepted) _equipment.OnConstants = _ => SecsAck.EAC.Busy; });
            await StartClient();
            Assert.That(_server.Feature.EquipmentConstants[0].Value.ToInt32(), Is.EqualTo(accepted ? 60 : 50));

            _equipment.OnConstants = _ => SecsAck.EAC.Ok;
            speed[0].Value = 50;
            Assert.That(await _client.Function.S2F15NewEquipmentConstantSend(speed), Is.EqualTo(SecsAck.EAC.Ok));
            await Restart();
            Assert.That(_server.Feature.EquipmentConstants[0].Value.ToInt32(), Is.EqualTo(50));
        }

        [Test]
        public async Task Data_Variables_Only_Go_With_Their_Event()
        {
            await Subscribe(Id(GemEvent.AlarmSet), Id(GemVariable.AlarmId));
            await _server.Function.S5F1AlarmReportSend(7);
            await AssertReceived("event " + Id(GemEvent.AlarmSet) + " 7");
            // Asked later, the value is not kept
            var reply = await _client.Function.Send(new SecsMessage(6, 15) { Body = U4(Ids + (uint)GemEvent.AlarmSet) });
            Assert.That(reply.Root[2][0][1][0].Count, Is.EqualTo(0));
        }

        [Test]
        public async Task Constant_Starts_With_Its_Default()
        {
            await Restart(f => f.EquipmentConstants.Add(new EquipmentConstant { Id = 30, Default = 5 }));
            Assert.That(await _client.Function.S2F13EquipmentConstantRequest(new SecsId[] { 30 }), Is.EqualTo(new Dictionary<SecsId, SecsValue> { [30] = 5 }));
        }

        [Test]
        public async Task Array_Constant_With_Only_A_Default_Survives_A_Restart()
        {
            static void Init(SecsGemServerFeature f) => f.EquipmentConstants.Add(new EquipmentConstant { Id = 30, Default = new uint[] { 1, 2 } });
            await Restart(Init);
            _server.Function.SetEquipmentConstant(30, new uint[] { 3 });

            // One element is stored like a single value, it has to be an array again
            await Restart(Init);
            Assert.That(_server.Feature.EquipmentConstants.Single(x => x.Id == 30).Value, Is.EqualTo((SecsValue)new uint[] { 3 }));
        }

        [Test]
        public async Task Failed_Terminal_And_Clock_Are_Reported()
        {
            _server.Feature.Edit(f => f.Terminals.Add(new Terminal { Id = 1 }));
            _equipment.OnTime = _ => throw new Exception("No clock");
            _equipment.OnText = _ => throw new Exception("No screen");
            foreach (var message in new[]
            {
                new SecsMessage(10, 3) { Body = L(B(1), A("x")) },
                new SecsMessage(10, 5) { Body = L(B(1), L(A("x"))) },
                new SecsMessage(10, 9) { Body = L(A("x")) },
                new SecsMessage(2, 31) { Body = A("2026-01-01T00:00:00") },
            })
            {
                Assert.That((await _client.Function.Send(message)).Root.ToByte(), Is.EqualTo(1), message.ToString());
            }
        }

        [Test]
        public async Task Untouched_Defaults_Are_Not_Stored()
        {
            await _client.Function.S5F3EnableDisableAlarmSend(7, true);
            await Restart(f => f.EquipmentConstants[0].Value = 55);
            Assert.That(_server.Feature.EquipmentConstants[0].Value.ToInt32(), Is.EqualTo(55));
            Assert.That(_applied, Is.Empty);
        }

        [Test]
        public async Task Stored_Settings_Of_An_Older_Equipment()
        {
            await Subscribe(10, 1, 3);
            await Subscribe(Id(GemEvent.AlarmSet), 1);
            await _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = 2, Value = 90 } });

            // Data variable 3 is gone and the limit is lower
            await Restart(f =>
            {
                f.DataVariables.Clear();
                f.EquipmentConstants.Clear();
                f.EquipmentConstants.Add(new EquipmentConstant { Id = 2, Value = 10, Max = 80 });
            });
            Assert.That(_server.Feature.EquipmentConstants[0].Value.ToInt32(), Is.EqualTo(10));
            Assert.That(_server.Feature.CollectionReports.Select(x => x.Id), Is.EqualTo(new[] { (SecsId)("R" + Id(GemEvent.AlarmSet)) }));
            await _server.Function.S6F11EventReportSend(10);
            await AssertReceived("event 10");
        }

        /// <summary>
        /// The host is told it failed, so the equipment must not use it either
        /// </summary>
        [Test]
        public async Task Setting_That_Can_Not_Be_Stored_Changes_Nothing()
        {
            _storage.Fail = true;
            var ex = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _client.Function.S5F3EnableDisableAlarmSend(7, true));
            Assert.That((ex.SecsMessage.S, ex.SecsMessage.F), Is.EqualTo((9, (byte)HsmsErrorCode.IllegalData)));
            Assert.That(_server.Feature.Alarms.Single(x => x.Id == 7).Enabled, Is.False);

            ex = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _client.Function.S2F43ResetSpooling(new() { [6] = Array.Empty<byte>() }));
            Assert.That((ex.SecsMessage.S, ex.SecsMessage.F), Is.EqualTo((9, (byte)HsmsErrorCode.IllegalData)));
            Assert.That(_server.Spool.Selection, Is.Empty);

            // The next one works again
            _storage.Fail = false;
            Assert.That(await _client.Function.S5F3EnableDisableAlarmSend(7, true));
            await Restart();
            Assert.That(_server.Feature.Alarms.Single(x => x.Id == 7).Enabled, Is.True);
        }

        [Test]
        public async Task Constants_That_Can_Not_Be_Stored_Are_Not_Applied()
        {
            _storage.Fail = true;
            Assert.That(await _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = 2, Value = 60 } }), Is.EqualTo(SecsAck.EAC.Busy));
            Assert.That(_applied, Is.Empty);
            Assert.That(_server.Feature.EquipmentConstants[0].Value.ToInt32(), Is.EqualTo(50));
        }

        /// <summary>
        /// The equipment already said yes, so a throw is its bug: only reported, the values are kept
        /// </summary>
        [Test]
        public async Task Constants_The_Equipment_Fails_To_Apply_Are_Reported()
        {
            var errors = new List<SecsGemException>();
            _equipment.OnError = errors.Add;
            _equipment.OnApply = _ => throw new Exception("PLC not reachable");
            Assert.That(await _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = 2, Value = 60 } }), Is.EqualTo(SecsAck.EAC.Ok));
            Assert.That(_server.Feature.EquipmentConstants[0].Value.ToInt32(), Is.EqualTo(60));
            Assert.That(errors, Is.Not.Empty);
        }

        /// <summary>
        /// Validated first, kept and stored, then applied: Feature already has them
        /// </summary>
        [Test]
        public async Task Constants_Are_Stored_Before_They_Are_Applied()
        {
            var seen = new List<string>();
            _equipment.OnConstants = _ =>
            {
                seen.Add("validate " + _server.Feature.EquipmentConstants[0].Value.ToInt32());
                return SecsAck.EAC.Ok;
            };
            _equipment.OnApply = _ => seen.Add("apply " + _server.Feature.EquipmentConstants[0].Value.ToInt32() + " " + _storage.GetSetting("constants")?.Contains("60"));
            Assert.That(await _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = 2, Value = 60 } }), Is.EqualTo(SecsAck.EAC.Ok));
            Assert.That(seen, Is.EqualTo(new[] { "validate 50", "apply 60 True" }));
        }

        [Test]
        public void Operator_Constant_That_Can_Not_Be_Stored_Throws()
        {
            _storage.Fail = true;
            Assert.Throws<SecsGemException>(() => _server.Function.SetEquipmentConstant(2, 70));
            Assert.That(_server.Feature.EquipmentConstants[0].Value.ToInt32(), Is.EqualTo(50));
        }

        /// <summary>
        /// Only what is stored writes, a status variable does not care about the disk
        /// </summary>
        [Test]
        public void Equipment_Edits_Do_Not_Need_The_Storage()
        {
            _storage.Fail = true;
            _server.Feature.Edit(f => f.StatusVariables[0].Value = 25);
            _server.Function.SetProcessState(3);
            Assert.That(_server.Feature.StatusVariables[0].Value.ToInt32(), Is.EqualTo(25));
        }

        [Test]
        public async Task Damaged_Settings_Do_Not_Stop_The_Equipment()
        {
            await Subscribe(10, 1);
            await _client.DisposeAsync();
            await _server.DisposeAsync();
            using (var storage = OpenStorage()) storage.SetSetting("reports", """[{"id":{"format":"Nope","value":1}}]""");
            await StartServer();
            await StartClient();
            await _server.Function.S6F11EventReportSend(10);
            await AssertReceived("event 10");
        }

        #endregion

        #region Spool

        private async Task Disconnect()
        {
            await _client.DisposeAsync();
            await _server.State.WaitForConnection(GemConnectionState.Disconnected, 3000);
        }

        private async Task<bool> SendLots(params string[] lots)
        {
            var sent = true;
            foreach (var x in lots)
            {
                sent &= await _server.Function.S6F11EventReportSend(10, new Dictionary<SecsId, SecsValue> { [3] = x });
            }
            return sent;
        }

        [Test]
        public async Task Without_Spooling_Nothing_Is_Kept()
        {
            await Subscribe(10, 3);
            await Disconnect();
            Assert.That(await SendLots("A"), Is.False);
            await StartClient(false);
            Assert.That(await _client.Function.S6F23RequestSpooledData(), Is.EqualTo(SecsAck.RSDA.NoSpooledData));
        }

        [TestCase(true)]
        [TestCase(false)]
        public async Task Nothing_Is_Spooled_Once_Someone_Goes_Offline(bool byHost)
        {
            await Subscribe(10, 3);
            await _client.Function.S2F43ResetSpooling(new() { [6] = Array.Empty<byte>() });
            await Disconnect();
            Assert.That(await SendLots("A"));
            if (byHost)
            {
                await StartClient(false);
                await _client.Function.S1F15RequestOffLine();
            }
            else
            {
                await _server.Function.GoOffline();
            }

            var errors = 0;
            _equipment.OnError = _ => errors++;
            Assert.That(await SendLots("B"), Is.False);
            Assert.That(await _server.Function.S5F1AlarmReportSend(7), Is.False);
            Assert.That(_server.Feature.Alarms.Single(x => x.Id == 7).Active);
            Assert.That(await _server.Function.S5F9ExceptionPostNotify("1", "T", "M", "R"), Is.False);
            Assert.That(errors, Is.Zero);
            Assert.That(_server.Spool.Count, Is.EqualTo(1));

            // An unknown id is still a mistake
            await AssertEx.ThrowAsync<SecsGemException>(() => _server.Function.S6F11EventReportSend(12345));

            if (!byHost) await StartClient(false);
            await _server.Function.GoOnlineRemote();
            Assert.That(await SendLots("C"));
            Assert.That(await _client.Function.S6F23RequestSpooledData(), Is.EqualTo(SecsAck.RSDA.Ok));
            await AssertReceived("event 10 A", "event 10 C");
        }

        [Test]
        public async Task Client_Is_Told_What_Can_Not_Be_Spooled()
        {
            var result = await _client.Function.S2F43ResetSpooling(new() { [1] = new byte[] { 1 }, [6] = new byte[] { 11 } });
            Assert.That(result.Accepted, Is.False);
            var (stream, error, functions) = result.Rejected.Single();
            Assert.That((stream, error), Is.EqualTo(((byte)1, SecsAck.STRACK.NotAllowed)));
            Assert.That(functions, Is.EqualTo(new byte[] { 1 }));
        }

        [Test]
        public async Task Spool_Survives_A_Restart()
        {
            await Subscribe(10, 3);
            Assert.That((await _client.Function.S2F43ResetSpooling(new() { [6] = new byte[] { 11 } })).Accepted);
            await Disconnect();
            await SendLots("A", "B");
            await _server.DisposeAsync();
            await StartServer();
            await StartClient();

            Assert.That((await Read(GemVariable.SpoolCountActual)).ToInt32(), Is.EqualTo(2));
            // Kept in order behind the others even though there is a connection
            await SendLots("C");
            Assert.That(_received, Is.Empty);
            Assert.That(await _client.Function.S6F23RequestSpooledData(), Is.EqualTo(SecsAck.RSDA.Ok));
            await AssertReceived("event 10 A", "event 10 B", "event 10 C");
            await TaskHelperWait(() => !_server.Spool.Active);
            await SendLots("D");
            await AssertReceived("event 10 D");
            Assert.That(await _client.Function.S6F23RequestSpooledData(), Is.EqualTo(SecsAck.RSDA.NoSpooledData));
        }

        private static async Task TaskHelperWait(Func<bool> condition)
        {
            for (var i = 0; i < 100 && !condition(); i++) await Task.Delay(30);
            Assert.That(condition());
        }

        [TestCase(false, "A,B")]
        [TestCase(true, "B,C")]
        public async Task Spool_Full(bool overwrite, string expected)
        {
            await _client.DisposeAsync();
            await _server.DisposeAsync();
            await StartServer(x => (x.SpoolMax, x.SpoolOverwrite) = (2, overwrite));
            await StartClient();
            await Subscribe(10, 3);
            await _client.Function.S2F43ResetSpooling(new() { [6] = Array.Empty<byte>() });
            await Disconnect();
            await SendLots("A", "B", "C");
            await StartClient();

            Assert.That((await Read(GemVariable.SpoolCountActual)).ToInt32(), Is.EqualTo(2));
            Assert.That((await Read(GemVariable.SpoolCountTotal)).ToInt32(), Is.EqualTo(3));
            Assert.That((await Read(GemVariable.SpoolFullTime)).ToText(), Is.Not.Empty);
            await _client.Function.S6F23RequestSpooledData();
            await AssertReceived(expected.Split(',').Select(x => "event 10 " + x).ToArray());
        }

        [TestCase(false, "A,B")]
        [TestCase(true, "D")]
        public async Task Spool_Size_Limit(bool overwrite, string expected)
        {
            await Subscribe(10, 3);
            await _client.Function.S2F43ResetSpooling(new() { [6] = Array.Empty<byte>() });
            (_server._option.SpoolMaxBytes, _server._option.SpoolOverwrite) = (1000, overwrite);
            await Disconnect();
            // The third is larger than the limit itself, the last only fits alone
            await SendLots(new string('A', 400), new string('B', 400), new string('C', 2000), new string('D', 900));
            await StartClient();
            await _client.Function.S6F23RequestSpooledData();
            await TaskHelperWait(() => !_server.Spool.Active);
            lock (_received) Assert.That(string.Join(",", _received.Select(x => x["event 10 ".Length])), Is.EqualTo(expected));
        }

        [Test]
        public async Task Spool_Purge_And_Selection()
        {
            await Subscribe(10, 3);
            await _client.Function.S2F43ResetSpooling(new() { [6] = Array.Empty<byte>() });
            foreach (var (stream, function, code) in new (byte, byte, byte)[] { (1, 1, 1), (99, 1, 2), (6, 3, 3), (6, 12, 4) })
            {
                var reply = await _client.Function.Send(new SecsMessage(2, 43) { Body = L(L(U1(stream), L(U1(function)))) });
                Assert.That(reply.Root[0].ToByte(), Is.EqualTo(1));
                Assert.That(reply.Root[1][0][1].ToByte(), Is.EqualTo(code), $"S{stream}F{function}");
            }

            await Disconnect();
            await SendLots("A");
            await StartClient();
            Assert.That(await _client.Function.S6F23RequestSpooledData(purge: true), Is.EqualTo(SecsAck.RSDA.Ok));
            Assert.That(_server.Spool.Active, Is.False);
            await SendLots("B");
            await AssertReceived("event 10 B");
        }

        private string Event(GemEvent x) => $"event {Id(x)}";

        [Test]
        public async Task Spool_Activated_And_Deactivated_Are_Reported()
        {
            await Subscribe(10, 3);
            await Subscribe(Id(GemEvent.SpoolingActivated));
            await Subscribe(Id(GemEvent.SpoolingDeactivated));
            await _client.Function.S2F43ResetSpooling(new() { [6] = Array.Empty<byte>() });
            await Disconnect();
            // The event itself is the first one kept
            await TaskHelperWait(() => _server.Spool.Count == 1);
            await SendLots("A");
            await StartClient();

            Assert.That(await _client.Function.S6F23RequestSpooledData(), Is.EqualTo(SecsAck.RSDA.Ok));
            await AssertReceived(Event(GemEvent.SpoolingActivated), "event 10 A", Event(GemEvent.SpoolingDeactivated));
        }

        /// <summary>
        /// The host takes its time with the first spooled message: a second S6F23 is busy, then the connection is lost.
        /// Nothing may be lost or sent twice, and the failure is reported with the next connection.
        /// </summary>
        [Test]
        public async Task Spool_Busy_And_Connection_Lost_While_Sending()
        {
            await Subscribe(10, 3);
            await Subscribe(Id(GemEvent.SpoolTransmitFailure));
            await _client.Function.S2F43ResetSpooling(new() { [6] = Array.Empty<byte>() });
            await Disconnect();
            await SendLots("A", "B");
            await StartClient();

            var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var gate = new ManualResetEventSlim();
            _host.Target = new FakeHost
            {
                OnEvent = _ =>
                {
                    entered.TrySetResult();
                    gate.Wait(5000);
                }
            };
            Assert.That(await _client.Function.S6F23RequestSpooledData(), Is.EqualTo(SecsAck.RSDA.Ok));
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(3));
            Assert.That(await _client.Function.S6F23RequestSpooledData(), Is.EqualTo(SecsAck.RSDA.Busy));

            await _server.Function.Separate();
            await _server.State.WaitForConnection(GemConnectionState.Disconnected, 3000);
            gate.Set();
            // A was not answered, so it is still there, and the failure is kept behind B
            await TaskHelperWait(() => _server.Spool.Count == 3);

            await _client.DisposeAsync();
            await Task.Delay(200);
            await StartClient();
            Assert.That(await _client.Function.S6F23RequestSpooledData(), Is.EqualTo(SecsAck.RSDA.Ok));
            await AssertReceived("event 10 A", "event 10 B", Event(GemEvent.SpoolTransmitFailure));
        }

        /// <summary>
        /// Aborts the first S6F11 it gets, handles the others as usual
        /// </summary>
        [Handler.SecsGemStream(6, 11)]
        [Handler.SecsGemFunctionType(Handler.SecsGemFunctionType.ReadOnly)]
        public class AbortFirstEvent : Handler.SecsGemClientStreamHandler
        {
            public static int Count;

            public override Task Execute()
            {
                if (Interlocked.Increment(ref Count) == 1) return Context.AbortAsync();
                return new Handler.SecsGemClientHandlerS6F11 { Context = Context }.Execute();
            }
        }

        [Test]
        public async Task Spooled_Message_Refused_By_The_Host_Does_Not_Block_The_Others()
        {
            await Subscribe(10, 3);
            await _client.Function.S2F43ResetSpooling(new() { [6] = Array.Empty<byte>() });
            await Disconnect();
            await SendLots("A", "B", "C");
            await StartClient();

            var errors = new System.Collections.Concurrent.ConcurrentQueue<SecsGemException>();
            _equipment.OnError = errors.Enqueue;
            AbortFirstEvent.Count = 0;
            _client.Handler.Register<AbortFirstEvent>();
            Assert.That(await _client.Function.S6F23RequestSpooledData(), Is.EqualTo(SecsAck.RSDA.Ok));
            await AssertReceived("event 10 B", "event 10 C");
            await TaskHelperWait(() => !_server.Spool.Active);
            // Nobody else is told that A is gone
            Assert.That(errors.Select(x => x.Code), Has.Member(SecsGemErrorCode.Aborted));
        }

        /// <summary>
        /// Holds back its reply until released, so the other side runs into T3
        /// </summary>
        [Handler.SecsGemStream(6, 11)]
        [Handler.SecsGemFunctionType(Handler.SecsGemFunctionType.ReadOnly)]
        public class LateEventReply : Handler.SecsGemClientStreamHandler
        {
            public static TaskCompletionSource Release = new();

            public override async Task Execute()
            {
                await Release.Task;
                await Context.ReplyAsync(B(0));
            }
        }

        [Handler.SecsGemStream(1, 1)]
        [Handler.SecsGemFunctionType(Handler.SecsGemFunctionType.Communication)]
        public class LateS1F2 : Handler.SecsGemServerStreamHandler
        {
            public static TaskCompletionSource Release = new();

            public override async Task Execute()
            {
                await Release.Task;
                await Context.ReplyAsync(L());
            }
        }

        /// <summary>
        /// Only a host that answered has the message, one that did not still gets it later
        /// </summary>
        [Test]
        public async Task Spooled_Message_The_Host_Does_Not_Answer_Is_Kept()
        {
            await Subscribe(10, 3);
            await _client.Function.S2F43ResetSpooling(new() { [6] = Array.Empty<byte>() });
            // The next link is made when this one closes
            _server._option.T3 = 1000;
            await Disconnect();
            await SendLots("A");
            await StartClient();

            var errors = new System.Collections.Concurrent.ConcurrentQueue<SecsGemException>();
            _equipment.OnError = errors.Enqueue;
            LateEventReply.Release = new();
            _client.Handler.Register<LateEventReply>();
            try
            {
                Assert.That(await _client.Function.S6F23RequestSpooledData(), Is.EqualTo(SecsAck.RSDA.Ok));
                await TaskHelperWait(() => errors.Any(x => x.Code == SecsGemErrorCode.ReplyTimeout));
                Assert.That(_server.Spool.Count, Is.EqualTo(1));
            }
            finally
            {
                LateEventReply.Release.TrySetResult();
            }
        }

        /// <summary>
        /// No answer is not the same as offline
        /// </summary>
        [Test]
        public async Task Are_You_Online_Without_An_Answer_Throws()
        {
            LateS1F2.Release = new();
            _server.Handler.Register<LateS1F2>();
            try
            {
                var ex = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _client.Function.S1F1AreYouOnline());
                Assert.That(ex.Code, Is.EqualTo(SecsGemErrorCode.ReplyTimeout));
            }
            finally
            {
                LateS1F2.Release.TrySetResult();
            }
        }

        /// <summary>
        /// Nobody waits for a standard event, so a host that refuses one is reported
        /// </summary>
        [Test]
        public async Task Refused_Standard_Event_Is_Reported()
        {
            await Subscribe(Id(GemEvent.ControlLocal));
            var errors = new System.Collections.Concurrent.ConcurrentQueue<SecsGemException>();
            _equipment.OnError = errors.Enqueue;
            AbortFirstEvent.Count = 0;
            _client.Handler.Register<AbortFirstEvent>();

            Assert.That(await _server.Function.GoOnlineLocal());
            await TaskHelperWait(() => errors.Any(x => (x.InnerException as SecsGemException)?.Code == SecsGemErrorCode.Aborted));
        }

        [Test]
        public async Task Alarms_Are_Spooled()
        {
            Assert.That(await _client.Function.S5F3EnableDisableAlarmSend(7, true));
            Assert.That((await _client.Function.S2F43ResetSpooling(new() { [5] = new byte[] { 1 } })).Accepted);
            await Disconnect();
            Assert.That(await _server.Function.S5F1AlarmReportSend(7));
            Assert.That(await _server.Function.S5F1AlarmReportSend(7, false));
            await StartClient();

            Assert.That(await _client.Function.S6F23RequestSpooledData(), Is.EqualTo(SecsAck.RSDA.Ok));
            await AssertReceived("alarm 7 True", "alarm 7 False");
        }

        /// <summary>
        /// S2F43 replaces the selection, an empty one turns spooling off
        /// </summary>
        [Test]
        public async Task Spool_Selection_Is_Replaced()
        {
            await Subscribe(10, 3);
            Assert.That(await _client.Function.S5F3EnableDisableAlarmSend(7, true));
            await _client.Function.S2F43ResetSpooling(new() { [6] = Array.Empty<byte>() });
            Assert.That((await _client.Function.S2F43ResetSpooling(new() { [5] = Array.Empty<byte>() })).Accepted);
            await Disconnect();
            Assert.That(await SendLots("A"), Is.False);
            Assert.That(await _server.Function.S5F1AlarmReportSend(7));
            await StartClient();
            Assert.That(await _client.Function.S6F23RequestSpooledData(), Is.EqualTo(SecsAck.RSDA.Ok));
            await AssertReceived("alarm 7 True");
            await TaskHelperWait(() => !_server.Spool.Active);

            Assert.That((await _client.Function.S2F43ResetSpooling(new())).Accepted);
            await Disconnect();
            Assert.That(await _server.Function.S5F1AlarmReportSend(7, false), Is.False);
            await StartClient();
            Assert.That(await _client.Function.S6F23RequestSpooledData(), Is.EqualTo(SecsAck.RSDA.NoSpooledData));
        }

        #endregion

        #region Trace

        [Test]
        public async Task Trace_In_Groups()
        {
            Assert.That(await _client.Function.S2F23TraceInitializeSend("T", TimeSpan.FromMilliseconds(50), 5, 2, new SecsId[] { 1, Id(GemVariable.ControlState) }), Is.EqualTo(SecsAck.TIAACK.Ok));
            await AssertReceived("trace T 2 20,5,20,5", "trace T 4 20,5,20,5", "trace T 5 20,5");
            await TaskHelperWait(() => _server.Traces.Count == 0);
        }

        [Test]
        public async Task Trace_Replace_Stop_And_Restart()
        {
            var period = TimeSpan.FromMilliseconds(100);
            await _client.Function.S2F23TraceInitializeSend(1, TimeSpan.FromHours(1), 1, 1, new SecsId[] { 1 });
            await _client.Function.S2F23TraceInitializeSend(1, period, 1000000, 1, new SecsId[] { 1 });
            await TaskHelperWait(() => { lock (_received) return _received.Contains("trace 1 1 20"); });

            await _client.Function.S2F23TraceInitializeSend(1, period, 0, 1, new SecsId[] { 1 });
            Assert.That(_server.Traces.Count, Is.EqualTo(0));

            // Not kept, the host sets it up again
            await _client.Function.S2F23TraceInitializeSend(1, period, 1000000, 1, new SecsId[] { 1 });
            await Restart();
            Assert.That(_server.Traces.Count, Is.EqualTo(0));
            await Task.Delay(period * 3);
            lock (_received) Assert.That(_received.Where(x => x.StartsWith("trace")), Is.Empty);
        }

        [Test]
        public async Task Trace_With_Too_Much_Data_Stops()
        {
            _server.Traces.MaxBufferedBytes = 10_000;
            _server.Feature.Edit(f => f.StatusVariables[0].Value = new string('X', 1000));
            var ids = Enumerable.Repeat((SecsId)1, 4).ToArray();
            await _client.Function.S2F23TraceInitializeSend("BIG", TimeSpan.FromMilliseconds(20), 100, 100, ids);
            await TaskHelperWait(() => _server.Traces.Count == 0);
            Assert.That(_received, Is.Empty);

            // What it held is free again, 8000 bytes fit
            await _client.Function.S2F23TraceInitializeSend("OK", TimeSpan.FromMilliseconds(20), 4, 2, ids);
            await TaskHelperWait(() => _server.Traces.Count == 0);
            await TaskHelperWait(() => { lock (_received) return _received.Count == 2; });
        }

        [Test]
        public async Task Trace_Counts_Small_Values_Too()
        {
            // 100 samples are 300 bytes on the wire but 100 objects in memory
            _server.Traces.MaxBufferedBytes = 5_000;
            _server.Feature.Edit(f => f.StatusVariables[0].Value = (byte)1);
            await _client.Function.S2F23TraceInitializeSend(1, TimeSpan.FromMilliseconds(10), 100, 100, new SecsId[] { 1 });
            await TaskHelperWait(() => _server.Traces.Count == 0);
            Assert.That(_received, Is.Empty);
        }

        [TestCase("000000", 1u, 1u, 1u, 3)]
        [TestCase("1", 1u, 1u, 1u, 3)]
        [TestCase("00000a", 1u, 1u, 1u, 3)]
        [TestCase("000001", 1u, 1u, 99u, 4)]
        [TestCase("000001", 1u, 2u, 1u, 5)]
        [TestCase("000001", 1u, 0u, 1u, 5)]
        [TestCase("000001", uint.MaxValue, uint.MaxValue, 1u, 5)]
        public async Task Trace_Rejected(string period, uint samples, uint group, uint id, int code)
        {
            var reply = await _client.Function.Send(new SecsMessage(2, 23) { Body = L(U4(1), A(period), U4(samples), U4(group), L(U4(id))) });
            Assert.That(reply.Root.ToByte(), Is.EqualTo(code));
        }

        #endregion

        #region Stream 9

        [TestCase(99, 1, 3)]
        [TestCase(1, 99, 5)]
        public async Task Unknown_Message(int s, int f, int error)
        {
            var ex = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _client.Function.Send(new SecsMessage((byte)s, (byte)f)));
            Assert.That(ex.SecsMessage.ToString(), Does.Contain($"S9F{error}"));
        }

        #endregion
    }
}
