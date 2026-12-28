using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Test.Helper;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State;
using System.Net;

namespace SecsGem.NetCore.Test.E2E
{
    /// <summary>
    /// Our equipment against a Python host
    /// </summary>
    [Category("E2E")]
    public class ServerE2ETest
    {
        private IPEndPoint _target;

        private SecsGemServer _server;

        private Peer _host;

        private FakeEquipment _equipment;

        [SetUp]
        public async Task Setup()
        {
            _target = Peer.GetFreeEndPoint();
            _host = await Peer.Start("host", _target.Port);
            _server = new(new SecsGemOption { Target = _target, StandardIdStart = null });
            var output = TestContext.Out;
            _equipment = new FakeEquipment { OnError = x => output.WriteLine($"server: {x}") };
            _server.Equipment = _equipment;

            _server.Feature.Edit(f =>
            {
                f.Device.Model = "Tool";
                f.Device.Revision = "1.0";
                // Ids on purpose in the range of U1, U2 and U4, the host uses the smallest type that fits
                f.StatusVariables.Add(new StatusVariable { Id = 1, Name = "State", Unit = "", Value = "IDLE" });
                f.StatusVariables.Add(new StatusVariable { Id = 300, Name = "Temp", Unit = "\u00B0C", Value = 25.5 });
                f.StatusVariables.Add(new StatusVariable { Id = 70000, Name = "Far", Unit = "mm", Value = 3u });
                f.EquipmentConstants.Add(new EquipmentConstant { Id = 20, Name = "Speed", Min = 0, Max = 500, Default = 50, Value = 50, Unit = "rpm" });
                f.DataVariables.Add(new DataVariable { Id = "LOT", Name = "Lot id", Unit = "" });
                f.DataVariables.Add(new DataVariable { Id = "COUNT", Name = "Wafer count", Unit = "pcs" });
                f.DataVariables.Add(new DataVariable { Id = 1000, Name = "Pressure", Unit = "Pa" });
                f.CollectionEvents.Add(new CollectionEvent { Id = 100, Name = "Started", DataVariables = { "LOT" } });
                f.Alarms.Add(new Alarm { Id = 7, Description = "Chamber too hot" });
                f.Commands.Add(new Command { Name = "START" });
                f.Terminals.Add(new Terminal { Id = 1, Name = "Main" });
                f.ProcessPrograms.Add(new ProcessProgram { Id = "OLD", Body = new byte[] { 1, 2 } });
            });

            await _server.StartAsync();
            await _host.Call("connect");
            Assert.That(await _host.Call("wait_communicating"), Is.EqualTo("true"));
        }

        [TearDown]
        public async Task TearDown()
        {
            _host?.Dispose();
            if (_server != null) await _server.DisposeAsync();
        }

        private async Task GoOnline() => Assert.That(await _host.Send(1, 17), Is.EqualTo("[\"S1F18\",0]"));

        /// <summary>
        /// Already online, a lost connection does not change that
        /// </summary>
        private async Task StillOnline() => Assert.That(await _host.Send(1, 17), Is.EqualTo("[\"S1F18\",2]"));

        // One message at a time
        [TestCase(1, 1, null, "['S1F2',['Tool','1.0']]")]
        [TestCase(1, 3, "[1,300,70000]", "['S1F4',['IDLE',25.5,3]]")]
        [TestCase(1, 3, "[]", "['S1F4',['IDLE',25.5,3]]")]
        [TestCase(1, 11, "[300]", "['S1F12',[{'SVID':300,'SVNAME':'Temp','UNITS':'\u00C2\u00B0C'}]]")]
        [TestCase(1, 13, null, "['S1F14',{'COMMACK':0,'MDLN':['Tool','1.0']}]")]
        [TestCase(1, 15, null, "['S1F16',0]")]
        [TestCase(1, 17, null, "['S1F18',2]")]
        [TestCase(1, 21, "['LOT']", "['S1F22',[{'VID':'LOT','DVVALNAME':'Lot id','UNITS':''}]]")]
        [TestCase(1, 21, "[1000]", "['S1F22',[{'VID':1000,'DVVALNAME':'Pressure','UNITS':'Pa'}]]")]
        [TestCase(1, 23, "[100]", "['S1F24',[{'CEID':100,'CENAME':'Started','VID':['LOT']}]]")]
        [TestCase(2, 13, "[20]", "['S2F14',[50]]")]
        [TestCase(2, 15, "[{'ECID':20,'ECV':60}]", "['S2F16',0]")]
        [TestCase(2, 15, "[{'ECID':20,'ECV':'60'}]", "['S2F16',0]")]
        [TestCase(2, 15, "[{'ECID':20,'ECV':501}]", "['S2F16',3]")]
        [TestCase(2, 15, "[{'ECID':21,'ECV':1}]", "['S2F16',1]")]
        [TestCase(2, 15, "[{'ECID':20,'ECV':60.5}]", "['S2F16',3]")]
        [TestCase(2, 29, "[20]", "['S2F30',[{'ECID':20,'ECNAME':'Speed','ECMIN':0,'ECMAX':500,'ECDEF':50,'UNITS':'rpm'}]]")]
        [TestCase(2, 33, "{'DATAID':0,'DATA':[{'RPTID':1,'VID':['LOT']}]}", "['S2F34',0]")]
        [TestCase(2, 33, "{'DATAID':0,'DATA':[{'RPTID':1,'VID':['NOPE']}]}", "['S2F34',4]")]
        [TestCase(2, 33, "{'DATAID':0,'DATA':[{'RPTID':1,'VID':['LOT',300,20]}]}", "['S2F34',0]")]
        [TestCase(2, 33, "{'DATAID':0,'DATA':[{'RPTID':1,'VID':[1]},{'RPTID':1,'VID':[1]}]}", "['S2F34',3]")]
        [TestCase(2, 35, "{'DATAID':0,'DATA':[{'CEID':100,'RPTID':[9]}]}", "['S2F36',5]")]
        [TestCase(2, 35, "{'DATAID':0,'DATA':[{'CEID':9,'RPTID':[]}]}", "['S2F36',4]")]
        [TestCase(2, 37, "{'CEED':true,'CEID':[100]}", "['S2F38',0]")]
        [TestCase(2, 37, "{'CEED':true,'CEID':[9]}", "['S2F38',1]")]
        [TestCase(2, 41, "{'RCMD':'START','PARAMS':[]}", "['S2F42',{'HCACK':0,'PARAMS':[]}]")]
        [TestCase(2, 41, "{'RCMD':'NOPE','PARAMS':[]}", "['S2F42',{'HCACK':1,'PARAMS':[]}]")]
        [TestCase(5, 3, "{'ALED':128,'ALID':7}", "['S5F4',0]")]
        [TestCase(5, 5, "[7]", "['S5F6',[{'ALCD':0,'ALID':7,'ALTX':'Chamber too hot'}]]")]
        [TestCase(5, 5, "[]", "['S5F6',[{'ALCD':0,'ALID':7,'ALTX':'Chamber too hot'}]]")]
        [TestCase(5, 7, null, "['S5F8',[]]")]
        [TestCase(6, 15, "100", "['S6F16',{'DATAID':0,'CEID':100,'RPT':[]}]")]
        [TestCase(7, 1, "{'PPID':'NEW','LENGTH':3}", "['S7F2',0]")]
        [TestCase(7, 5, "'OLD'", "['S7F6',{'PPID':'OLD','PPBODY':[1,2]}]")]
        [TestCase(7, 17, "['OLD']", "['S7F18',0]")]
        [TestCase(7, 17, "['NOPE']", "['S7F18',4]")]
        [TestCase(7, 19, null, "['S7F20',['OLD']]")]
        [TestCase(10, 3, "{'TID':1,'TEXT':'Hello'}", "['S10F4',0]")]
        public async Task Message(int s, int f, string data, string reply)
        {
            await GoOnline();
            Assert.That(await _host.Send(s, f, data?.Replace('\'', '"')), Is.EqualTo(reply.Replace('\'', '"')));
        }

        [Test]
        public async Task Command_With_A_Wrong_Parameter()
        {
            _equipment.OnCommand = _ => new CommandResult(SECS_RESPONSE.HCACK.ParameterError, ("LOT", SECS_RESPONSE.CPACK.InvalidValue));
            await GoOnline();
            Assert.That(await _host.Send(2, 41, "{\"RCMD\":\"START\",\"PARAMS\":[]}"), Is.EqualTo("[\"S2F42\",{\"HCACK\":3,\"PARAMS\":[{\"CPNAME\":\"LOT\",\"CPACK\":2}]}]"));
        }

        [Test]
        public async Task Clock()
        {
            await GoOnline();
            Assert.That(await _host.Send(2, 17), Does.Match("^\\[\"S2F18\",\"\\d{4}-\\d\\d-\\d\\dT[^\"]+\"\\]$"));
        }

        [Test]
        public async Task Text_Encoding_Of_The_Host()
        {
            await _server.DisposeAsync();
            _host.Dispose();
            _host = await Peer.Start("host", _target.Port);
            await using var server = new SecsGemServer(new SecsGemOption { Target = _target, TextEncoding = System.Text.Encoding.Latin1 });
            server.Feature.Edit(f => f.StatusVariables.Add(new StatusVariable { Id = 1, Name = "Temp", Unit = "\u00B0C" }));
            await server.StartAsync();
            await _host.Call("connect");
            await _host.Call("wait_communicating");
            await GoOnline();
            Assert.That(await _host.Send(1, 11, "[1]"), Does.Contain("\"UNITS\":\"\u00B0C\""));
        }

        [Test]
        public async Task Report_With_Every_Kind_Of_Variable()
        {
            await GoOnline();
            await _host.Call("subscribe", 100, new object[] { 300, 20, "LOT" }, "RPT");
            await _server.Function.S6F11EventReportSend(100, new Dictionary<SecsId, object> { ["LOT"] = "LOT-1" });
            Assert.That(await _host.Call("events"), Is.EqualTo("[[\"event\",100,\"RPT\",{\"300\":25.5,\"20\":50,\"LOT\":\"LOT-1\"}]]"));
        }

        [Test]
        public async Task Trace()
        {
            await GoOnline();
            Assert.That(await _host.Send(2, 23, "{\"TRID\":\"T1\",\"DSPER\":\"00000010\",\"TOTSMP\":4,\"REPGSZ\":2,\"SVID\":[300,70000]}"), Is.EqualTo("[\"S2F24\",0]"));
            var events = "";
            for (var i = 0; i < 20 && !events.Contains("\"T1\",4"); i++) events += await _host.Events();
            Assert.That(events, Does.Contain("[\"trace\",\"T1\",2,[25.5,3,25.5,3]]").And.Contain("[\"trace\",\"T1\",4,[25.5,3,25.5,3]]"));

            Assert.That(await _host.Send(2, 23, "{\"TRID\":1,\"DSPER\":\"000001\",\"TOTSMP\":1,\"REPGSZ\":1,\"SVID\":[999]}"), Is.EqualTo("[\"S2F24\",4]"));
        }

        [Test]
        public async Task Journey_Connection_Lost_With_Spooling()
        {
            await GoOnline();
            await _host.Call("subscribe", 100, new[] { "LOT" }, 1000);
            Assert.That(await _host.Send(2, 43, "[{\"STRID\":6,\"FCNID\":[11]}]"), Is.EqualTo("[\"S2F44\",{\"RSPACK\":0,\"DATA\":[]}]"));
            Assert.That(await _host.Send(6, 23, "0"), Is.EqualTo("[\"S6F24\",2]"));

            await _host.Call("disconnect");
            await _server.State.WaitForConnection(GemConnectionState.Disconnected, 3000);
            foreach (var lot in new[] { "A", "B", "C" })
            {
                await _server.Function.S6F11EventReportSend(100, new Dictionary<SecsId, object> { ["LOT"] = lot });
            }

            await _host.Call("connect");
            await _host.Call("wait_communicating");
            await StillOnline();
            Assert.That(await _host.Send(6, 23, "0"), Is.EqualTo("[\"S6F24\",0]"));
            var events = "";
            for (var i = 0; i < 20 && !events.Contains("\"C\""); i++) events += await _host.Events();
            Assert.That(events.Replace("][", ","), Is.EqualTo("[" + string.Join(",", "ABC".Select(x => $"[\"event\",100,1000,{{\"LOT\":\"{x}\"}}]")) + "]"));

            // Direct again
            await AssertInactive();
            await _server.Function.S6F11EventReportSend(100, new Dictionary<SecsId, object> { ["LOT"] = "C" });
            Assert.That(await _host.Events(), Does.Contain("\"C\""));
        }

        private async Task AssertInactive()
        {
            for (var i = 0; i < 30 && _server.Spool.Active; i++) await Task.Delay(50);
            Assert.That(_server.Spool.Active, Is.False);
        }

        [Test]
        public async Task Unknown_Messages()
        {
            await GoOnline();
            // secsgem does not connect the error with the message it sent, so that one times out
            Assert.ThrowsAsync<InvalidOperationException>(() => _host.Send(2, 21, "\"X\""));
            Assert.That(await _host.Events(), Is.EqualTo("[[\"error\",5]]"));
            Assert.ThrowsAsync<InvalidOperationException>(() => _host.Send(14, 1, "{\"OBJSPEC\":\"\",\"OBJTYPE\":\"\",\"OBJID\":[],\"FILTER\":[],\"ATTRID\":[]}"));
            Assert.That(await _host.Events(), Is.EqualTo("[[\"error\",3]]"));
        }

        [Test]
        public async Task Journey_Production_Run()
        {
            var feature = _server.Feature;
            object lot = null;
            _equipment.OnCommand = x =>
            {
                lot = x.Params["LOT"];
                feature.Edit(f => f.StatusVariables[0].Value = "RUNNING " + lot);
                return SECS_RESPONSE.HCACK.Ok;
            };

            // Host takes control, before that the tool refuses to work
            Assert.That(await _host.Send(1, 3, "[1]"), Is.EqualTo("[\"S1F0\",null]"));
            await GoOnline();
            Assert.That(_server.State.Control, Is.EqualTo(GemControlState.OnlineRemote));

            // Subscribe to the start event and the alarm
            await _host.Call("subscribe", 100, new object[] { "LOT", "COUNT", 1000 }, 1000);
            Assert.That(feature.CollectionEvents[0].Enabled, Is.True);
            Assert.That(await _host.Send(5, 3, "{\"ALED\":128,\"ALID\":7}"), Is.EqualTo("[\"S5F4\",0]"));

            // Recipe
            var body = new string('R', 3000);
            Assert.That(await _host.Send(7, 1, "{\"PPID\":\"R1\",\"LENGTH\":3000}"), Is.EqualTo("[\"S7F2\",0]"));
            Assert.That(await _host.Send(7, 3, $"{{\"PPID\":\"R1\",\"PPBODY\":\"{body}\"}}"), Is.EqualTo("[\"S7F4\",0]"));
            Assert.That(await _host.Send(7, 19), Is.EqualTo("[\"S7F20\",[\"OLD\",\"R1\"]]"));
            Assert.That(feature.ProcessPrograms[1].Body, Is.EqualTo(System.Text.Encoding.ASCII.GetBytes(body)));

            // Start the lot, the tool reports it with the linked values
            Assert.That(await _host.Send(2, 41, "{\"RCMD\":\"START\",\"PARAMS\":[{\"CPNAME\":\"LOT\",\"CPVAL\":\"LOT-42\"}]}"), Does.Contain("\"HCACK\":0"));
            await _server.Function.S6F11EventReportSend(100, new Dictionary<SecsId, object> { ["LOT"] = lot, ["COUNT"] = 25, [1000] = 1.5 });
            Assert.That(await _host.Events(), Is.EqualTo("[[\"event\",100,1000,{\"LOT\":\"LOT-42\",\"COUNT\":25,\"1000\":1.5}]]"));
            Assert.That(await _host.Send(1, 3, "[1]"), Is.EqualTo("[\"S1F4\",[\"RUNNING LOT-42\"]]"));

            // Something goes wrong and the operator calls for help
            await _server.Function.S5F1AlarmReportSend(7);
            Assert.That(await _host.Events(), Is.EqualTo("[[\"alarm\",7,128,\"Chamber too hot\"]]"));
            await _server.Function.S5F1AlarmReportSend(7, false);
            Assert.That(await _host.Events(), Is.EqualTo("[[\"alarm\",7,0,\"Chamber too hot\"]]"));
            await _server.Function.S10F1TerminalRequest(1, "Need help");
            Assert.That(await _host.Events(), Is.EqualTo("[[\"terminal\",1,\"Need help\"]]"));

            // Host lets go of the tool
            Assert.That(await _host.Send(1, 15), Is.EqualTo("[\"S1F16\",0]"));
            Assert.That(await _host.Send(2, 41, "{\"RCMD\":\"START\",\"PARAMS\":[]}"), Is.EqualTo("[\"S2F0\",null]"));
            await _host.Call("disconnect");
            await _server.State.WaitForConnection(GemConnectionState.Disconnected, 3000);
        }

        [Test]
        public async Task Journey_Host_Crash_And_Takeover()
        {
            await GoOnline();
            await _host.Call("subscribe", 100, new[] { "LOT" }, 1000);

            for (var i = 0; i < 3; i++)
            {
                _host.Dispose();
                await _server.State.WaitForConnection(GemConnectionState.Disconnected, 3000);
                _host = await Peer.Start("host", _target.Port);
                await _host.Call("connect");
                Assert.That(await _host.Call("wait_communicating"), Is.EqualTo("true"));
                await StillOnline();
            }

            // Configuration made by the first host is still there
            var linked = _server.Feature.CollectionEvents.Single(x => x.Id == 100).CollectionReports;
            Assert.That(_server.Feature.CollectionReports.Where(x => linked.Contains(x.Id)).SelectMany(x => x.Variables).Select(x => x.Id), Is.EqualTo(new SecsId[] { "LOT" }));
        }
    }
}
