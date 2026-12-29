using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Test.E2E
{
    /// <summary>
    /// The operator at the Python tool switches to local, back to remote, then takes it offline.
    /// The host follows from the events GEM requires, is refused going online while the operator has it, and gets it back.
    /// </summary>
    public class HostEquipmentOperatorJourney : ClientJourney
    {
        // Ids secsgem uses for the events GEM requires, and its ControlState variable
        private const uint Offline = 1, Local = 2, Remote = 3, ControlState = 1002;

        [Test]
        public async Task Run()
        {
            var report = new CollectionReport { Id = 1, Variables = new() { new() { Id = ControlState } } };
            Assert.That(await _client.Function.S2F33DefineReport(1, new[] { report }), Is.EqualTo(SECS_RESPONSE.DRACK.Ok));
            var events = new SecsId[] { Offline, Local, Remote };
            Assert.That(await _client.Function.S2F35LinkEventReport(1, events.Select(x => new CollectionEvent { Id = x, CollectionReports = new() { 1 } }).ToArray()), Is.EqualTo(SECS_RESPONSE.LRACK.Ok));
            Assert.That(await _client.Function.S2F37EnableDisableEventReport(true, events), Is.True);

            await _equipment.Call("go_local");
            Assert.That(await Received(), Is.EqualTo("event 2 4"));
            await _equipment.Call("go_remote");
            Assert.That(await Received(), Is.EqualTo("event 3 5"));

            await _equipment.Call("go_offline");
            Assert.That(await Received(), Is.EqualTo("event 1 1"));
            Assert.That(await _client.Function.S1F17RequestOnline(), Is.False);
            Assert.That(_client.State.EquipmentOnline, Is.False);

            // The operator lets the host have it again, the tool asks if the host is there
            await _equipment.Call("go_online");
            Assert.That(() => _equipment.Call("control_state").Result, Does.Contain("ONLINE").And.Not.Contain("OFFLINE").After(3000, 50));
            Assert.That(await _client.Function.S1F1AreYouOnline(), Is.True);
            Assert.That(_client.State.EquipmentOnline, Is.True);
        }
    }
}
