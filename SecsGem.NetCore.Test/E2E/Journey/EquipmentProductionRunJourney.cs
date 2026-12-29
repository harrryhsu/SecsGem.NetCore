using SecsGem.NetCore.Standard;
using SecsGem.NetCore.State;

namespace SecsGem.NetCore.Test.E2E
{
    /// <summary>
    /// A normal lot: the host takes control, subscribes, loads a recipe, starts the lot, handles an alarm and lets go
    /// </summary>
    public class EquipmentProductionRunJourney : ServerJourney
    {
        [Test]
        public async Task Run()
        {
            var feature = _server.Feature;
            SecsValue lot = default;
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
            await _server.Function.S6F11EventReportSend(100, new Dictionary<SecsId, SecsValue> { ["LOT"] = lot, ["COUNT"] = 25, [1000] = 1.5 });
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
            await Disconnect();
        }
    }
}
