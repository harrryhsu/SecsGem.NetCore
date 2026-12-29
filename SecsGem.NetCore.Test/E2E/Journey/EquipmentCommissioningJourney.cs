namespace SecsGem.NetCore.Test.E2E
{
    /// <summary>
    /// A new tool is connected to the factory: the host finds out what it has, sets it up, and the tool keeps that over a restart
    /// </summary>
    public class EquipmentCommissioningJourney : ServerJourney
    {
        protected override void Configure(SecsGemOption option) => option.Storage = new Storage.SqliteStorage(_storage);

        [Test]
        public async Task Run()
        {
            // Who are you, before going online
            Assert.That(await _host.Send(1, 13), Is.EqualTo("[\"S1F14\",{\"COMMACK\":0,\"MDLN\":[\"Tool\",\"1.0\"]}]"));
            await GoOnline();
            Assert.That(await _host.Send(1, 1), Is.EqualTo("[\"S1F2\",[\"Tool\",\"1.0\"]]"));

            // Everything there is, an empty list means all of them
            Assert.That(await _host.Send(1, 11, "[]"), Does.Contain("\"SVID\":1,").And.Contain("\"SVID\":300,").And.Contain("\"SVID\":70000,"));
            Assert.That(await _host.Send(1, 21, "[]"), Does.Contain("\"VID\":\"LOT\"").And.Contain("\"VID\":\"COUNT\"").And.Contain("\"VID\":1000"));
            Assert.That(await _host.Send(1, 23, "[]"), Is.EqualTo("[\"S1F24\",[{\"CEID\":100,\"CENAME\":\"Started\",\"VID\":[\"LOT\"]}]]"));
            Assert.That(await _host.Send(2, 29, "[]"), Is.EqualTo("[\"S2F30\",[{\"ECID\":20,\"ECNAME\":\"Speed\",\"ECMIN\":0,\"ECMAX\":500,\"ECDEF\":50,\"UNITS\":\"rpm\"}]]"));
            Assert.That(await _host.Send(5, 5, "[]"), Is.EqualTo("[\"S5F6\",[{\"ALCD\":0,\"ALID\":7,\"ALTX\":\"Chamber too hot\"}]]"));

            // Set it up the way the factory wants it, a typo is refused and changes nothing
            Assert.That(await _host.Send(2, 15, "[{\"ECID\":20,\"ECV\":120},{\"ECID\":20,\"ECV\":9999}]"), Is.EqualTo("[\"S2F16\",3]"));
            Assert.That(await _host.Send(2, 13, "[20]"), Is.EqualTo("[\"S2F14\",[50]]"));
            Assert.That(await _host.Send(2, 15, "[{\"ECID\":20,\"ECV\":120}]"), Is.EqualTo("[\"S2F16\",0]"));
            await _host.Call("subscribe", 100, new object[] { "LOT", 300, 20 }, 1000);
            Assert.That(await _host.Send(5, 3, "{\"ALED\":128,\"ALID\":7}"), Is.EqualTo("[\"S5F4\",0]"));
            Assert.That(await _host.Send(2, 43, "[{\"STRID\":6,\"FCNID\":[11]}]"), Is.EqualTo("[\"S2F44\",{\"RSPACK\":0,\"DATA\":[]}]"));

            // The tool is restarted, the host has to go online again but nothing else
            await Restart();
            await GoOnline();
            Assert.That(await _host.Send(2, 13, "[20]"), Is.EqualTo("[\"S2F14\",[120]]"));
            Assert.That(await _host.Send(5, 7), Is.EqualTo("[\"S5F8\",[{\"ALCD\":0,\"ALID\":7,\"ALTX\":\"Chamber too hot\"}]]"));
            // A data variable has no value of its own, it is empty here
            Assert.That(await _host.Send(6, 15, "100"), Is.EqualTo("[\"S6F16\",{\"DATAID\":0,\"CEID\":100,\"RPT\":[{\"RPTID\":1000,\"V\":[[],25.5,120]}]}]"));
            await Event(100, "LOT-1");
            Assert.That(await _host.Events(), Is.EqualTo("[[\"event\",100,1000,{\"LOT\":\"LOT-1\",\"300\":25.5,\"20\":120}]]"));

            // Spooling too
            await Disconnect();
            Assert.That(await Event(100, "LOT-2"), Is.True);
            await Reconnect();
            Assert.That(await _host.Send(6, 23, "0"), Is.EqualTo("[\"S6F24\",0]"));
            Assert.That(await EventsUntil("LOT-2"), Does.Contain("\"LOT\":\"LOT-2\""));
        }
    }
}
