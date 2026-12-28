using SecsGem.NetCore.Enum;
using SecsGem.NetCore.State;

namespace SecsGem.NetCore.Test.E2E
{
    /// <summary>
    /// The operator takes the tool to local for maintenance, then offline, then gives it back to the host.
    /// The host sees every change from the events GEM requires and is only refused what the state does not allow.
    /// </summary>
    public class EquipmentOperatorControlJourney : ServerJourney
    {
        protected override void Configure(SecsGemOption option) => option.StandardIdStart = 900000;

        private const string Start = "{\"RCMD\":\"START\",\"PARAMS\":[]}";

        [Test]
        public async Task Run()
        {
            var state = IdOf(GemVariable.ControlState);
            await GoOnline();
            foreach (var standard in new[] { GemEvent.ControlOffline, GemEvent.ControlLocal, GemEvent.ControlRemote })
            {
                var id = IdOf(standard);
                await _host.Call("subscribe", id, new[] { state }, id);
            }
            Assert.That(await _host.Send(2, 41, Start), Does.Contain("\"HCACK\":0"));

            // Maintenance, the host can still watch and set up but not run anything
            await _server.Function.GoOnlineLocal();
            Assert.That(await EventsUntil("event"), Is.EqualTo($"[[\"event\",{IdOf(GemEvent.ControlLocal)},{IdOf(GemEvent.ControlLocal)},{{\"{state}\":4}}]]"));
            Assert.That(await _host.Send(2, 41, Start), Is.EqualTo("[\"S2F0\",null]"));
            Assert.That(await _host.Send(2, 15, "[{\"ECID\":20,\"ECV\":60}]"), Is.EqualTo("[\"S2F0\",null]"));
            Assert.That(await _host.Send(1, 3, "[1]"), Is.EqualTo("[\"S1F4\",[\"IDLE\"]]"));
            Assert.That(await _host.Send(5, 3, "{\"ALED\":128,\"ALID\":7}"), Is.EqualTo("[\"S5F4\",0]"));
            await _server.Function.S5F1AlarmReportSend(7);
            Assert.That(await _host.Events(), Is.EqualTo("[[\"alarm\",7,128,\"Chamber too hot\"]]"));

            // Offline, the host can not bring it back
            await _server.Function.GoOffline();
            Assert.That(await EventsUntil("event"), Does.Contain($"[\"event\",{IdOf(GemEvent.ControlOffline)}"));
            Assert.That(await _host.Send(1, 3, "[1]"), Is.EqualTo("[\"S1F0\",null]"));
            Assert.That(await _host.Send(1, 17), Is.EqualTo("[\"S1F18\",1]"));
            Assert.That(_server.State.Control, Is.EqualTo(GemControlState.EquipmentOffline));
            // Nobody gets to know about it while offline
            Assert.That(await _server.Function.S5F1AlarmReportSend(7, false), Is.False);

            // Back to the host
            await _server.Function.GoOnlineRemote();
            Assert.That(await EventsUntil("event"), Does.Contain($"{{\"{state}\":5}}"));
            Assert.That(await _host.Send(2, 41, Start), Does.Contain("\"HCACK\":0"));
            Assert.That(await _host.Send(2, 15, "[{\"ECID\":20,\"ECV\":60}]"), Is.EqualTo("[\"S2F16\",0]"));
        }
    }
}
