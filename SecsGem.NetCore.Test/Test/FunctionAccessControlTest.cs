using SecsGem.NetCore.Event.Common;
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
        public async Task Message_Event_Is_Emitted_On_Both_Sides()
        {
            var server = new List<string>();
            var client = new List<string>();
            _server.OnEvent += (sender, evt) =>
            {
                if (evt is SecsGemMessageEvent e) server.Add($"S{e.Message.S}F{e.Message.F}");
                return Task.CompletedTask;
            };
            _client.OnEvent += (sender, evt) =>
            {
                if (evt is SecsGemMessageEvent e) client.Add($"S{e.Message.S}F{e.Message.F}");
                return Task.CompletedTask;
            };

            await _client.Function.S1F17RequestOnline();
            await _server.Function.S10F1TerminalRequest(1, "Test");

            Assert.That(server, Is.EqualTo(new[] { "S1F17" }));
            Assert.That(client, Is.EqualTo(new[] { "S10F1" }));
        }
    }
}
