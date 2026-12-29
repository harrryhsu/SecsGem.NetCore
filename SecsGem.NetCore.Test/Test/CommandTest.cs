using Secs4Net;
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
            var ack = await _client.Function.S2F41HostCommandSend("TEST1", new Dictionary<string, SecsValue> { });
            Assert.That(ack.Code, Is.EqualTo(SECS_RESPONSE.HCACK.InvalidCommand));

            var testVal = "1";
            _server.Equipment = new FakeEquipment
            {
                OnCommand = x =>
                {
                    if (x.Command.Name == "TEST") testVal = x.Params["Key"].ToText();
                    return SECS_RESPONSE.HCACK.Ok;
                }
            };

            ack = await _client.Function.S2F41HostCommandSend("TEST", new Dictionary<string, SecsValue> { { "Key", "2" } });
            Assert.That(ack.Code, Is.EqualTo(SECS_RESPONSE.HCACK.Ok));
            Assert.That(testVal, Is.EqualTo("2"));
        }

        [Test]
        public async Task Client_Gets_The_Wrong_Parameter()
        {
            _server.Equipment = new FakeEquipment { OnCommand = _ => new CommandResult(SECS_RESPONSE.HCACK.ParameterError, ("LOT", SECS_RESPONSE.CPACK.InvalidValue)) };
            var result = await _client.Function.S2F41HostCommandSend("TEST", new() { ["LOT"] = "" });
            Assert.That(result.Code, Is.EqualTo(SECS_RESPONSE.HCACK.ParameterError));
            Assert.That(result.Parameters, Is.EqualTo(new[] { ("LOT", SECS_RESPONSE.CPACK.InvalidValue) }));
        }

        [TestCase(41)]
        [TestCase(49)]
        public async Task Wrong_Parameter_Is_Named(byte function)
        {
            _server.Equipment = new FakeEquipment { OnCommand = _ => new CommandResult(SECS_RESPONSE.HCACK.ParameterError, ("LOT", SECS_RESPONSE.CPACK.InvalidValue)) };
            var item = function == 41 ? Item.L(Item.A("TEST"), Item.L()) : Item.L(Item.U4(0), Item.A(""), Item.A("TEST"), Item.L());
            var reply = await _client.Function.Send(new SecsMessage(2, function) { SecsItem = item });

            Assert.That(reply.SecsItem[0].FirstValue<byte>(), Is.EqualTo((byte)SECS_RESPONSE.HCACK.ParameterError));
            var parameter = reply.SecsItem[1].Items.Single();
            Assert.That(parameter[0].GetString(), Is.EqualTo("LOT"));
            Assert.That(parameter[1].Format, Is.EqualTo(function == 41 ? SecsFormat.Binary : SecsFormat.U1));
            Assert.That(parameter[1].FirstValue<byte>(), Is.EqualTo((byte)SECS_RESPONSE.CPACK.InvalidValue));
        }
    }
}