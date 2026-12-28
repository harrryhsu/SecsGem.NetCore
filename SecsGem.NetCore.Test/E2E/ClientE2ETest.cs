using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Event.Client;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State.Client;
using SecsGem.NetCore.Test.Helper;
using System.Collections.Concurrent;
using System.Net;

namespace SecsGem.NetCore.Test.E2E
{
    /// <summary>
    /// Our host against a Python equipment
    /// </summary>
    [Category("E2E")]
    public class ClientE2ETest
    {
        private IPEndPoint _target;

        private SecsGemClient _client;

        private Peer _equipment;

        private readonly ConcurrentQueue<string> _received = new();

        [SetUp]
        public async Task Setup()
        {
            _received.Clear();
            _target = Peer.GetFreeEndPoint();
            _equipment = await Peer.Start("equipment", _target.Port);
            await _equipment.Call("connect");

            _client = new(new SecsGemOption { Target = _target, ActiveConnect = true, T3 = 3000 });
            _client.OnEvent += (_, evt) =>
            {
                if (evt is SecsGemCollectionEventEvent ce)
                {
                    var values = ce.CollectionEvent.CollectionReports.SelectMany(x => x.Variables).Select(x => x.Value);
                    _received.Enqueue($"event {ce.CollectionEvent.Id} {string.Join(",", values)}");
                }
                if (evt is SecsGemAlarmEvent alarm) _received.Enqueue($"alarm {alarm.Alarm.Id} {alarm.Alarm.Active} {alarm.Alarm.Code} {alarm.Alarm.Description}");
                return Task.CompletedTask;
            };
            await Connect();
        }

        [TearDown]
        public async Task TearDown()
        {
            if (_client != null) await _client.DisposeAsync();
            _equipment?.Dispose();
        }

        private async Task Connect()
        {
            for (var i = 0; ; i++)
            {
                try
                {
                    await _client.ConnectAsync();
                    break;
                }
                catch (Exception) when (i < 10)
                {
                    await Task.Delay(200);
                }
            }
            await _client.State.WaitForState(GemClientStateModel.ControlOffLine, 5000);
            Assert.That(await _client.Function.S1F17RequestOnline(), Is.True);
        }

        private async Task<string> Received()
        {
            for (var i = 0; i < 30; i++)
            {
                if (_received.TryDequeue(out var res)) return res;
                await Task.Delay(100);
            }
            return null;
        }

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
            Assert.That(values, Is.EqualTo(new Dictionary<SecsId, object> { [1] = "IDLE", [300] = 250u }));
        }

        [Test]
        public async Task Equipment_Constants()
        {
            var info = (await _client.Function.S2F29EquipmentConstantNamelistRequest(new SecsId[] { 20 })).Single();
            Assert.That($"{info.Id} {info.Name} {info.Min} {info.Max} {info.Default} {info.Unit}", Is.EqualTo("20 Speed 0 500 50 rpm"));
            Assert.That(await _client.Function.S2F13EquipmentConstantRequest(new SecsId[] { 20 }), Is.EqualTo(new Dictionary<SecsId, object> { [20] = 50u }));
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
            Task<SECS_RESPONSE.EAC> Set(object value) => _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = 20, Value = value } });
            Assert.That(await Set(60u), Is.EqualTo(SECS_RESPONSE.EAC.Ok));
            Assert.That(await Set(501u), Is.EqualTo(SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange));
            Assert.That((await _client.Function.S2F13EquipmentConstantRequest(new SecsId[] { 20 }))[20], Is.EqualTo(60));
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
            Assert.That(await _client.Function.S2F41HostCommandSend("NOPE", new()), Is.EqualTo(SECS_RESPONSE.HCACK.InvalidCommand));
        }

        private async Task Subscribe()
        {
            var report = new CollectionReport { Id = 1000, Variables = new() { new() { Id = "LOT" }, new() { Id = "COUNT" } } };
            Assert.That(await _client.Function.S2F33DefineReport(1, new[] { report }), Is.EqualTo(SECS_RESPONSE.DRACK.Ok));
            Assert.That(await _client.Function.S2F35LinkEventReport(1, new[] { new CollectionEvent { Id = 100, CollectionReports = new() { report } } }), Is.EqualTo(SECS_RESPONSE.LRACK.Ok));
            Assert.That(await _client.Function.S2F37EnableDisableEventReport(true, new SecsId[] { 100 }), Is.True);
        }

        [Test]
        public async Task Status_Variable_In_Report_Of_Text_Ids()
        {
            var report = new CollectionReport { Id = "RPT", Variables = new() { new() { Id = 300 }, new() { Id = "LOT" } } };
            Assert.That(await _client.Function.S2F33DefineReport(1, new[] { report }), Is.EqualTo(SECS_RESPONSE.DRACK.Ok));
            Assert.That(await _client.Function.S2F35LinkEventReport(1, new[] { new CollectionEvent { Id = "DONE", CollectionReports = new() { report } } }), Is.EqualTo(SECS_RESPONSE.LRACK.Ok));
            Assert.That(await _client.Function.S2F37EnableDisableEventReport(true, new SecsId[] { "DONE" }), Is.True);
            await _equipment.Call("trigger", "DONE");
            Assert.That(await Received(), Is.EqualTo("event DONE 250,LOT-1"));
        }

        [Test]
        public async Task Journey_Production_Run()
        {
            await Subscribe();
            await _client.Function.S5F3EnableDisableAlarmSend(7, true);

            // Acknowledged first, finished later with the event
            var ack = await _client.Function.S2F41HostCommandSend("START", new() { ["LOT"] = "LOT-42" });
            Assert.That((int)ack, Is.EqualTo(4));
            Assert.That(await Received(), Is.EqualTo("event 100 LOT-42,25"));
            Assert.That((await _client.Function.S1F3SelectedEquipmentStatusRequest(new SecsId[] { 1 }))[1], Is.EqualTo("RUNNING"));

            await _equipment.Call("set_alarm", 7);
            Assert.That(await Received(), Is.EqualTo("alarm 7 True 4 Chamber too hot"));
            await _equipment.Call("clear_alarm", 7);
            Assert.That(await Received(), Is.EqualTo("alarm 7 False 4 Chamber too hot"));

            await _client.Function.S1F15RequestOffLine();
            Assert.That(_client.State.Current, Is.EqualTo(GemClientStateModel.ControlOffLine));
            Assert.That(await _equipment.Call("control_state"), Does.Contain("OFFLINE"));
        }

        [Test]
        public async Task Journey_Equipment_Restart()
        {
            await Subscribe();

            _equipment.Dispose();
            await _client.State.WaitForState(GemClientStateModel.Disconnected, 3000);

            _equipment = await Peer.Start("equipment", _target.Port);
            await _equipment.Call("connect");
            await Connect();

            // The new process forgot everything, so the host has to subscribe again
            await Subscribe();
            await _equipment.Call("trigger", 100);
            Assert.That(await Received(), Is.EqualTo("event 100 LOT-1,25"));
        }
    }
}
