using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Test.Helper;

namespace SecsGem.NetCore.Test.Test
{
    public class TimeTest : SecsGemTestBase
    {
        [Test]
        public async Task Get_Time()
        {
            var timeStr = await _client.Function.S2F17DateAndTimeRequest();
            var success = DateTime.TryParse(timeStr, out var serverTime);
            Assert.That(success, Is.True);
            Assert.That(serverTime - DateTime.Now, Is.LessThan(TimeSpan.FromSeconds(1)));
        }

        [TestCase(SecsTimeFormat.Short, "yyMMddHHmmss")]
        [TestCase(SecsTimeFormat.Long, "yyyyMMddHHmmssff")]
        public async Task Time_Format_Of_Older_Hosts(SecsTimeFormat format, string pattern)
        {
            _server._option.TimeFormat = _client._option.TimeFormat = format;
            string received = null;
            Equipment.Target = new FakeEquipment { OnTime = x => (received = x) != null };

            var sent = await _client.Function.S2F17DateAndTimeRequest();
            await _client.Function.S2F31DateAndTimeSetRequest(DateTime.Now);
            foreach (var text in new[] { sent, received })
            {
                Assert.That(DateTime.ParseExact(text, pattern, System.Globalization.CultureInfo.InvariantCulture), Is.EqualTo(DateTime.Now).Within(5).Seconds);
            }
        }

        [Test]
        public async Task Set_Time()
        {
            DateTime serverTime = DateTime.MinValue;
            Equipment.Target = new FakeEquipment { OnTime = x => DateTime.TryParse(x, out serverTime) };

            var success = await _client.Function.S2F31DateAndTimeSetRequest("test");
            Assert.That(success, Is.False);
            Assert.That(serverTime, Is.EqualTo(DateTime.MinValue));

            success = await _client.Function.S2F31DateAndTimeSetRequest(DateTime.Now);
            Assert.That(success, Is.True);
            Assert.That(serverTime - DateTime.Now, Is.LessThan(TimeSpan.FromSeconds(1)));
        }
    }
}