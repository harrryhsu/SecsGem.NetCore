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

        [Test]
        public async Task Set_Time()
        {
            DateTime serverTime = DateTime.MinValue;
            _server.Equipment = new FakeEquipment { OnTime = x => DateTime.TryParse(x, out serverTime) };

            var success = await _client.Function.S2F31DateAndTimeSetRequest("test");
            Assert.That(success, Is.False);
            Assert.That(serverTime, Is.EqualTo(DateTime.MinValue));

            success = await _client.Function.S2F31DateAndTimeSetRequest(DateTime.Now);
            Assert.That(success, Is.True);
            Assert.That(serverTime - DateTime.Now, Is.LessThan(TimeSpan.FromSeconds(1)));
        }
    }
}