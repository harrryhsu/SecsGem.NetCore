using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Test.Test
{
    public class EquipmentConstantTest : SecsGemTestBase
    {
        public EquipmentConstant EC = new()
        {
            Id = 1,
            Name = "Test",
            Unit = "/g",
            Min = 1,
            Max = 200,
            Value = 100,
            Default = 100
        };

        public override async Task Setup()
        {
            await base.Setup();
            _server.Feature.EquipmentConstants.Add(EC);
        }

        [Test]
        public async Task Get_Equipment_Constant()
        {
            var vs = await _client.Function.S2F29EquipmentConstantNamelistRequest();
            var values = await _client.Function.S2F13EquipmentConstantRequest(new uint[] { EC.Id });

            Assert.That(vs.Count(), Is.EqualTo(1));
            Assert.That(values.Count(), Is.EqualTo(1));

            var vf = vs.First();
            vf.Value = values[vf.Id];

            Assert.Multiple(() =>
            {
                Assert.That(vf.Id, Is.EqualTo(EC.Id));
                Assert.That(vf.Unit, Is.EqualTo(EC.Unit));
                Assert.That(vf.Name, Is.EqualTo(EC.Name));
                Assert.That(vf.Value, Is.EqualTo(EC.Value));
                Assert.That(vf.Default, Is.EqualTo(EC.Default));
                Assert.That(vf.Min, Is.EqualTo(EC.Min));
                Assert.That(vf.Max, Is.EqualTo(EC.Max));
            });
        }

        [Test]
        public async Task Get_Equipment_Constant_Event_Callback()
        {
            _server.OnEvent += async (sender, evt) =>
            {
                if (evt is SecsGemGetEquipmentConstantEvent ecEvt)
                {
                    foreach (var item in ecEvt.Params)
                    {
                        item.Value = 105;
                    }
                }
            };

            var vs = await _client.Function.S2F29EquipmentConstantNamelistRequest();
            var values = await _client.Function.S2F13EquipmentConstantRequest(new uint[] { EC.Id });

            Assert.That(vs.Count(), Is.EqualTo(1));
            Assert.That(values.Count(), Is.EqualTo(1));

            var vf = vs.First();
            vf.Value = values[vf.Id];

            Assert.Multiple(() =>
            {
                Assert.That(vf.Id, Is.EqualTo(EC.Id));
                Assert.That(vf.Unit, Is.EqualTo(EC.Unit));
                Assert.That(vf.Name, Is.EqualTo(EC.Name));
                Assert.That(vf.Value, Is.EqualTo(105));
                Assert.That(vf.Default, Is.EqualTo(EC.Default));
                Assert.That(vf.Min, Is.EqualTo(EC.Min));
                Assert.That(vf.Max, Is.EqualTo(EC.Max));
            });
        }

        [Test]
        public async Task Set_Equipment_Constant()
        {
            var ack = await _client.Function.S2F15NewEquipmentConstantSend(new List<EquipmentConstant> { new() { Id = EC.Id, Value = -5 } });
            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange));

            ack = await _client.Function.S2F15NewEquipmentConstantSend(new List<EquipmentConstant> { new() { Id = EC.Id, Value = 205 } });
            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange));

            ack = await _client.Function.S2F15NewEquipmentConstantSend(new List<EquipmentConstant> { new() { Id = EC.Id + 1, Value = 10 } });
            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.EAC.OneOrMoreConstantDoNotExist));

            ack = await _client.Function.S2F15NewEquipmentConstantSend(new List<EquipmentConstant> { new() { Id = EC.Id, Value = 50 } });
            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.EAC.Ok));
            Assert.That(_server.Feature.EquipmentConstants.First().Value, Is.EqualTo(50));
        }

        [Test]
        public async Task Get_All_Equipment_Constants_By_Default()
        {
            _server.Feature.EquipmentConstants.Add(new EquipmentConstant { Id = 7, Value = 70 });

            var values = await _client.Function.S2F13EquipmentConstantRequest();
            Assert.That(values, Is.EqualTo(new Dictionary<uint, int> { [EC.Id] = EC.Value, [7] = 70 }));
        }

        [Test]
        public async Task Get_Unknown_Equipment_Constant()
        {
            var nullSeen = false;
            _server.OnEvent += (sender, evt) =>
            {
                if (evt is SecsGemGetEquipmentConstantEvent e) nullSeen = e.Params.Any(x => x == null);
                return Task.CompletedTask;
            };

            var values = await _client.Function.S2F13EquipmentConstantRequest(new uint[] { 99, EC.Id });
            Assert.That(values, Is.EqualTo(new Dictionary<uint, int> { [EC.Id] = EC.Value }));
            Assert.That(nullSeen, Is.False);
        }

        [Test]
        public async Task Rejected_Set_Changes_Nothing()
        {
            var before = EC.Value;
            var ack = await _client.Function.S2F15NewEquipmentConstantSend(new EquipmentConstant[]
            {
                new() { Id = EC.Id, Value = 60 },
                new() { Id = 99, Value = 1 },
            });

            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.EAC.OneOrMoreConstantDoNotExist));
            Assert.That(EC.Value, Is.EqualTo(before));
        }
    }
}
