using SecsGem.NetCore.Test.Helper;

namespace SecsGem.NetCore.Test.E2E
{
    /// <summary>
    /// One message at a time, our equipment against a Python host
    /// </summary>
    public class ServerE2ETest : ServerJourney
    {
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
            _equipment.OnCommand = _ => new CommandResult(SecsAck.HCACK.ParameterError, ("LOT", SecsAck.CPACK.InvalidValue));
            await GoOnline();
            Assert.That(await _host.Send(2, 41, "{\"RCMD\":\"START\",\"PARAMS\":[]}"), Is.EqualTo("[\"S2F42\",{\"HCACK\":3,\"PARAMS\":[{\"CPNAME\":\"LOT\",\"CPACK\":2}]}]"));
        }

        [Test]
        public async Task Exception_Post()
        {
            await GoOnline();
            Assert.That(await _server.Function.S5F9ExceptionPostNotify("HEATER", "Hardware", "Heater relay stuck", "Replace the relay"), Is.True);
            Assert.That(await _host.Events(), Is.EqualTo("[[\"exception\",\"HEATER\",\"Hardware\",\"Heater relay stuck\"]]"));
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
            try
            {
                await using var server = new SecsGemServer(new SecsGemOption { Target = _target, TextEncoding = System.Text.Encoding.Latin1 });
                server.Feature.Edit(f => f.StatusVariables.Add(new StatusVariable { Id = 1, Name = "Temp", Unit = "\u00B0C" }));
                await server.StartAsync();
                await _host.Call("connect");
                await _host.Call("wait_communicating");
                await GoOnline();
                Assert.That(await _host.Send(1, 11, "[1]"), Does.Contain("\"UNITS\":\"\u00B0C\""));
            }
            finally
            {
                SecsValue.TextEncoding = System.Text.Encoding.UTF8;
            }
        }

        [Test]
        public async Task Report_With_Every_Kind_Of_Variable()
        {
            await GoOnline();
            await _host.Call("subscribe", 100, new object[] { 300, 20, "LOT" }, "RPT");
            await _server.Function.S6F11EventReportSend(100, new Dictionary<SecsId, SecsValue> { ["LOT"] = "LOT-1" });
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
        public async Task Unknown_Messages()
        {
            await GoOnline();
            // secsgem does not connect the error with the message it sent, so that one times out
            Assert.ThrowsAsync<InvalidOperationException>(() => _host.Send(2, 21, "\"X\""));
            Assert.That(await _host.Events(), Is.EqualTo("[[\"error\",5]]"));
            Assert.ThrowsAsync<InvalidOperationException>(() => _host.Send(14, 1, "{\"OBJSPEC\":\"\",\"OBJTYPE\":\"\",\"OBJID\":[],\"FILTER\":[],\"ATTRID\":[]}"));
            Assert.That(await _host.Events(), Is.EqualTo("[[\"error\",3]]"));
        }
    }
}
