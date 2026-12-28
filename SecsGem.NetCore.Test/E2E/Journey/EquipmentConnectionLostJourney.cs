namespace SecsGem.NetCore.Test.E2E
{
    /// <summary>
    /// The network goes down in the middle of a lot. The host asked for spooling and gets every event in order.
    /// </summary>
    public class EquipmentConnectionLostJourney : ServerJourney
    {
        [Test]
        public async Task Run()
        {
            await GoOnline();
            await _host.Call("subscribe", 100, new[] { "LOT" }, 1000);
            Assert.That(await _host.Send(2, 43, "[{\"STRID\":6,\"FCNID\":[11]}]"), Is.EqualTo("[\"S2F44\",{\"RSPACK\":0,\"DATA\":[]}]"));
            Assert.That(await _host.Send(6, 23, "0"), Is.EqualTo("[\"S6F24\",2]"));

            await Disconnect();
            foreach (var lot in new[] { "A", "B", "C" }) Assert.That(await Event(100, lot), Is.True);

            await Reconnect();
            await StillOnline();
            Assert.That(await _host.Send(6, 23, "0"), Is.EqualTo("[\"S6F24\",0]"));
            var events = await EventsUntil("\"C\"");
            Assert.That(events, Is.EqualTo("[" + string.Join(",", "ABC".Select(x => $"[\"event\",100,1000,{{\"LOT\":\"{x}\"}}]")) + "]"));

            // Direct again
            await AssertSpoolInactive();
            await Event(100, "D");
            Assert.That(await _host.Events(), Does.Contain("\"D\""));
        }
    }
}
