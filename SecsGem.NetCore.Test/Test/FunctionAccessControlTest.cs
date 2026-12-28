using SecsGem.NetCore.Error;
using SecsGem.NetCore.Test.Helper;

namespace SecsGem.NetCore.Test.Test
{
    public class FunctionAccessControlTest : SecsGemTestBase
    {
        protected override async Task AfterSetup()
        {
        }

        [Test]
        public async Task Check_Function_Access_Control()
        {
            await AssertEx.ThrowAsync<SecsGemTransactionException>(async () =>
            {
                var ecs = await _client.Function.S2F29EquipmentConstantNamelistRequest();
            });

            await _client.Function.S1F17RequestOnline();
            await _server.Function.GoOnlineLocal();

            await AssertEx.DoesNotThrowAsync(async () =>
            {
                var ecs = await _client.Function.S2F29EquipmentConstantNamelistRequest();
            });

            await AssertEx.ThrowAsync<SecsGemTransactionException>(async () =>
            {
                var ecs = await _client.Function.S2F31DateAndTimeSetRequest(DateTime.Now);
            });

            await _server.Function.GoOnlineRemote();

            await AssertEx.DoesNotThrowAsync(async () =>
            {
                var ecs = await _client.Function.S2F31DateAndTimeSetRequest(DateTime.Now);
            });
        }

        [Test]
        public async Task Received_Messages_Can_Be_Logged_On_Both_Sides()
        {
            var server = new List<string>();
            var client = new List<string>();
            _server.MessageReceived += x => server.Add($"S{x.S}F{x.F}");
            _client.MessageReceived += x => client.Add($"S{x.S}F{x.F}");
            // Only for logging, the message is handled either way
            _server.MessageReceived += _ => throw new Exception("Log full");

            await _client.Function.S1F17RequestOnline();
            await _server.Function.S10F1TerminalRequest(1, "Test");

            Assert.That(server, Is.EqualTo(new[] { "S1F17" }));
            Assert.That(client, Is.EqualTo(new[] { "S10F1" }));
        }
    }
}
