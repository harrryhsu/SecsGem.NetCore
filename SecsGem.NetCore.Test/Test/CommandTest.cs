using SecsGem.NetCore.Test.Helper;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Test.Test
{
    public class CommandTest : SecsGemTestBase
    {
        public override async Task Setup()
        {
            await base.Setup();
            _server.Feature.Edit(f => f.Commands.Add(new Command
            {
                Name = "TEST",
                Description = "TEST DESCRIPTION",
            }));
        }

        [Test]
        public async Task Command_Send()
        {
            var ack = await _client.Function.S2F41HostCommandSend("TEST1", new Dictionary<string, object> { });
            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.HCACK.InvalidCommand));

            var testVal = "1";
            _server.Equipment = new FakeEquipment
            {
                OnCommand = x =>
                {
                    if (x.Command.Name == "TEST") testVal = x.Params["Key"] as string;
                    return SECS_RESPONSE.HCACK.Ok;
                }
            };

            ack = await _client.Function.S2F41HostCommandSend("TEST", new Dictionary<string, object> { { "Key", "2" } });
            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.HCACK.Ok));
            Assert.That(testVal, Is.EqualTo("2"));
        }
    }
}