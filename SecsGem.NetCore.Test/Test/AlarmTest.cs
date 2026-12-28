using Secs4Net;
using SecsGem.NetCore.Event.Client;
using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Test.Test
{
    public class AlarmTest : SecsGemTestBase
    {
        private Alarm _alarm;

        public override async Task Setup()
        {
            await base.Setup();
            _alarm = new()
            {
                Id = 1,
                Description = "Test",
                Enabled = true,
            };
            _server.Feature.Alarms.Add(_alarm);
        }

        [Test]
        public async Task Alarm_Toggle()
        {
            await _client.Function.S5F3EnableDisableAlarmSend(1, false);
            Assert.That(_alarm.Enabled, Is.False);

            await _client.Function.S5F3EnableDisableAlarmSend(1, true);
            Assert.That(_alarm.Enabled, Is.True);
        }

        [Test]
        public async Task Get_Alarm_Definitions()
        {
            var alarms = await _client.Function.S5F5ListAlarmsRequest();
            Assert.That(alarms.Count(), Is.EqualTo(1));
            var fa = alarms.First();
            Assert.That(fa.Id, Is.EqualTo(_alarm.Id));
            Assert.That(fa.Description, Is.EqualTo(_alarm.Description));
            Assert.That(fa.Enabled, Is.EqualTo(_alarm.Enabled));

            alarms = await _client.Function.S5F5ListAlarmsRequest(new SecsId[] { 5 });
            Assert.That(alarms.Count(), Is.EqualTo(1));
            fa = alarms.First();
            Assert.That(fa.Id, Is.EqualTo((SecsId)5));
            Assert.That(fa.Description, Is.EqualTo(string.Empty));
            Assert.That(fa.Enabled, Is.EqualTo(false));
        }

        [Test]
        public async Task Get_Enabled_Alarm_Definitions()
        {
            var alarms = await _client.Function.S5F7ListEnabledAlarmRequest();
            Assert.That(alarms.Count(), Is.EqualTo(1));

            await _client.Function.S5F3EnableDisableAlarmSend(1, false);
            alarms = await _client.Function.S5F7ListEnabledAlarmRequest();
            Assert.That(alarms.Count(), Is.EqualTo(0));
        }

        [Test]
        public async Task Alarm_Send()
        {
            Alarm alarm = null;
            _client.OnEvent += async (sender, evt) =>
            {
                if (evt is SecsGemAlarmEvent nevt)
                {
                    alarm = nevt.Alarm;
                }
            };

            await _client.Function.S5F3EnableDisableAlarmSend(1, false);
            await _server.Function.S5F1AlarmReportSend(1);
            Assert.That(alarm, Is.Null);

            await _client.Function.S5F3EnableDisableAlarmSend(1, true);
            await _server.Function.S5F1AlarmReportSend(1);
            Assert.That(alarm, Is.Not.Null);
            Assert.That(alarm.Id, Is.EqualTo((SecsId)1));
        }

        [Test]
        public async Task Toggle_Unknown_Alarm_Is_Rejected()
        {
            var reply = await _client.Function.Send(new SecsMessage(5, 3) { SecsItem = Item.L(Item.B(128), Item.U4(99)) });
            Assert.That(reply.SecsItem.FirstValue<byte>(), Is.Not.EqualTo(0));
        }

        [Test]
        public async Task Alarm_Set_And_Clear()
        {
            var received = new List<(bool Active, byte Code)>();
            _client.OnEvent += (sender, evt) =>
            {
                if (evt is SecsGemAlarmEvent e) received.Add((e.Alarm.Active, e.Alarm.Code));
                return Task.CompletedTask;
            };
            _alarm.Code = 4;

            await _server.Function.S5F1AlarmReportSend(1);
            Assert.That((await _client.Function.S5F5ListAlarmsRequest()).Single().Active, Is.True);
            await _server.Function.S5F1AlarmReportSend(1, false);
            Assert.That((await _client.Function.S5F5ListAlarmsRequest()).Single().Active, Is.False);

            Assert.That(received, Is.EqualTo(new[] { (true, (byte)4), (false, (byte)4) }));
        }

        [Test]
        public async Task Text_Id()
        {
            _server.Feature.Alarms.Add(new Alarm { Id = "HOT", Description = "Too hot" });
            var received = new List<SecsId>();
            _client.OnEvent += (_, evt) =>
            {
                if (evt is SecsGemAlarmEvent e) received.Add(e.Alarm.Id);
                return Task.CompletedTask;
            };

            await _client.Function.S5F3EnableDisableAlarmSend("HOT", true);
            await _server.Function.S5F1AlarmReportSend("HOT");
            Assert.That(received, Is.EqualTo(new SecsId[] { "HOT" }));

            var alarms = await _client.Function.S5F5ListAlarmsRequest(new SecsId[] { "HOT", 1 });
            Assert.That(alarms.Select(x => (x.Id, x.Active, x.Enabled)), Is.EqualTo(new[] { ((SecsId)"HOT", true, true), ((SecsId)1, false, true) }));
        }
    }
}
