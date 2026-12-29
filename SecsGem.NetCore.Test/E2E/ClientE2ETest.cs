using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Test.Helper;

namespace SecsGem.NetCore.Test.E2E
{
    /// <summary>
    /// One message at a time, our host against a Python equipment
    /// </summary>
    public class ClientE2ETest : ClientJourney
    {
        [Test]
        public async Task Identity()
        {
            await _client.Function.S1F13EstablishCommunicationsRequest();
            Assert.That($"{_client.Device.Model} {_client.Device.Revision}", Is.EqualTo("PyTool 1.2.3"));
            Assert.That(await _client.Function.S1F1AreYouOnline(), Is.True);
        }

        [Test]
        public async Task Status_Variables()
        {
            var names = await _client.Function.S1F11StatusVariableNamelistRequest(new SecsId[] { 1, 300 });
            Assert.That(names.Select(x => $"{x.Id} {x.Name}"), Is.EqualTo(new[] { "1 State", "300 Temperature" }));

            var values = await _client.Function.S1F3SelectedEquipmentStatusRequest(new SecsId[] { 1, 300 });
            Assert.That(values, Is.EqualTo(new Dictionary<SecsId, SecsValue> { [1] = "IDLE", [300] = 250u }));
        }

        [Test]
        public async Task Equipment_Constants()
        {
            var info = (await _client.Function.S2F29EquipmentConstantNamelistRequest(new SecsId[] { 20 })).Single();
            Assert.That($"{info.Id} {info.Name} {info.Min} {info.Max} {info.Default} {info.Unit}", Is.EqualTo("20 Speed 0 500 50 rpm"));
            Assert.That(await _client.Function.S2F13EquipmentConstantRequest(new SecsId[] { 20 }), Is.EqualTo(new Dictionary<SecsId, SecsValue> { [20] = 50u }));
        }

        [Test]
        public async Task Alarms()
        {
            // Not S5F5, the package wants a list where the standard has an array
            await _client.Function.S5F3EnableDisableAlarmSend(7, true);
            var alarms = await _client.Function.S5F7ListEnabledAlarmRequest();
            Assert.That(alarms.Select(x => $"{x.Id} {x.Description}"), Is.EqualTo(new[] { "7 Chamber too hot" }));
        }

        [Test]
        public async Task Set_Equipment_Constant()
        {
            Task<SECS_RESPONSE.EAC> Set(SecsValue value) => _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = 20, Value = value } });
            Assert.That(await Set(60u), Is.EqualTo(SECS_RESPONSE.EAC.Ok));
            Assert.That(await Set(501u), Is.EqualTo(SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange));
            Assert.That((await _client.Function.S2F13EquipmentConstantRequest(new SecsId[] { 20 }))[20].ToInt32(), Is.EqualTo(60));
        }

        [Test]
        public async Task Equipment_Without_The_Function()
        {
            // The package has no clock and answers S9F5
            var ex = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _client.Function.S2F17DateAndTimeRequest());
            Assert.That(ex.SecsMessage.ToString(), Does.Contain("S9F5"));
        }

        [Test]
        public async Task Equipment_Asks_Are_You_There()
        {
            Assert.That(await _equipment.Send(1, 1), Is.EqualTo("[\"S1F2\",[]]"));
        }

        [Test]
        public async Task Rejections()
        {
            Assert.That(await _client.Function.S2F37EnableDisableEventReport(true, new SecsId[] { 9 }), Is.False);
            Assert.That((await _client.Function.S2F41HostCommandSend("NOPE", new())).Code, Is.EqualTo(SECS_RESPONSE.HCACK.InvalidCommand));
        }

        [Test]
        public async Task Status_Variable_In_Report_Of_Text_Ids()
        {
            var report = new CollectionReport { Id = "RPT", Variables = new() { new() { Id = 300 }, new() { Id = "LOT" } } };
            Assert.That(await _client.Function.S2F33DefineReport(1, new[] { report }), Is.EqualTo(SECS_RESPONSE.DRACK.Ok));
            Assert.That(await _client.Function.S2F35LinkEventReport(1, new[] { new CollectionEvent { Id = "DONE", CollectionReports = new() { report.Id } } }), Is.EqualTo(SECS_RESPONSE.LRACK.Ok));
            Assert.That(await _client.Function.S2F37EnableDisableEventReport(true, new SecsId[] { "DONE" }), Is.True);
            await _equipment.Call("trigger", "DONE");
            Assert.That(await Received(), Is.EqualTo("event DONE 250,LOT-1"));
        }
    }
}
