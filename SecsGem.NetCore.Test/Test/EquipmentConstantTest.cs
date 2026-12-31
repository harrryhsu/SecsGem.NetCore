using static SecsGem.NetCore.SecsValue;
using SecsGem.NetCore.Test.Helper;

namespace SecsGem.NetCore.Test.Test
{
    public class EquipmentConstantTest : SecsGemTestBase
    {
        private IEquipmentConstant EC => _server.Feature.EquipmentConstants[0];

        private static EquipmentConstant Create() => new()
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
            _server.Feature.Edit(f => f.EquipmentConstants.Add(Create()));
        }

        [Test]
        public async Task Get_Equipment_Constant()
        {
            var vs = await _client.Function.S2F29EquipmentConstantNamelistRequest();
            var values = await _client.Function.S2F13EquipmentConstantRequest(new SecsId[] { EC.Id });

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
        public async Task Set_Equipment_Constant()
        {
            var ack = await _client.Function.S2F15NewEquipmentConstantSend(new List<EquipmentConstant> { new() { Id = EC.Id, Value = -5 } });
            Assert.That(ack, Is.EqualTo(SecsAck.EAC.OneOrMoreValueOutOfRange));

            ack = await _client.Function.S2F15NewEquipmentConstantSend(new List<EquipmentConstant> { new() { Id = EC.Id, Value = 205 } });
            Assert.That(ack, Is.EqualTo(SecsAck.EAC.OneOrMoreValueOutOfRange));

            ack = await _client.Function.S2F15NewEquipmentConstantSend(new List<EquipmentConstant> { new() { Id = 2, Value = 10 } });
            Assert.That(ack, Is.EqualTo(SecsAck.EAC.OneOrMoreConstantDoNotExist));

            ack = await _client.Function.S2F15NewEquipmentConstantSend(new List<EquipmentConstant> { new() { Id = EC.Id, Value = 50 } });
            Assert.That(ack, Is.EqualTo(SecsAck.EAC.Ok));
            Assert.That(_server.Feature.EquipmentConstants.First().Value.ToInt32(), Is.EqualTo(50));
        }

        [TestCase(false, SecsAck.EAC.OneOrMoreValueOutOfRange)]
        [TestCase(true, SecsAck.EAC.Busy)]
        public async Task Equipment_Does_Not_Apply_The_Value(bool crash, SecsAck.EAC expected)
        {
            _server.Feature.Edit(f => f.EquipmentConstants.Add(new EquipmentConstant { Id = 7, Value = 70 }));
            var before = EC.Value;
            Equipment.Target = new FakeEquipment
            {
                OnConstants = constants =>
                {
                    Assert.That(constants.Select(x => x.Value.ToInt32()), Is.EqualTo(new[] { 50, 71 }));
                    return crash ? throw new Exception("PLC not reachable") : expected;
                }
            };

            var ack = await _client.Function.S2F15NewEquipmentConstantSend(new EquipmentConstant[] { new() { Id = EC.Id, Value = 50 }, new() { Id = 7, Value = 71 } });
            Assert.That(ack, Is.EqualTo(expected));
            Assert.That(_server.Feature.EquipmentConstants.Select(x => x.Value), Is.EqualTo(new[] { before, 70 }));
        }

        [Test]
        public async Task Get_All_Equipment_Constants_By_Default()
        {
            _server.Feature.Edit(f => f.EquipmentConstants.Add(new EquipmentConstant { Id = 7, Value = 70 }));

            var values = await _client.Function.S2F13EquipmentConstantRequest();
            Assert.That(values, Is.EqualTo(new Dictionary<SecsId, SecsValue> { [EC.Id] = EC.Value, [7] = 70 }));
        }

        [Test]
        public async Task Get_Unknown_Equipment_Constant()
        {
            var values = await _client.Function.S2F13EquipmentConstantRequest(new SecsId[] { 99, EC.Id });
            Assert.That(values, Is.EqualTo(new Dictionary<SecsId, SecsValue> { [EC.Id] = EC.Value }));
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

            Assert.That(ack, Is.EqualTo(SecsAck.EAC.OneOrMoreConstantDoNotExist));
            Assert.That(EC.Value, Is.EqualTo(before));
        }

        [Test]
        public async Task Constant_Keeps_Its_Type()
        {
            var ratio = new EquipmentConstant { Id = 2, Name = "Ratio", Value = 0.5, Min = 0, Max = 1.5 };
            var recipe = new EquipmentConstant { Id = 3, Name = "Recipe", Value = "A" };
            _server.Feature.Edit(f => f.EquipmentConstants.AddRange(new[] { ratio, recipe }));

            Task<SecsAck.EAC> Set(SecsId id, SecsValue value) => _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = id, Value = value } });

            // The host may send another format, the constant keeps its own
            Assert.That(await Set(2, "1.25"), Is.EqualTo(SecsAck.EAC.Ok));
            Assert.That(_server.Feature.EquipmentConstants[1].Value, Is.EqualTo((SecsValue)1.25));
            Assert.That(await Set(1, 60L), Is.EqualTo(SecsAck.EAC.Ok));
            Assert.That(EC.Value, Is.EqualTo((SecsValue)60));
            Assert.That(await Set(3, "B"), Is.EqualTo(SecsAck.EAC.Ok));

            Assert.That(await Set(2, 1.6), Is.EqualTo(SecsAck.EAC.OneOrMoreValueOutOfRange));
            Assert.That(await Set(2, double.NaN), Is.EqualTo(SecsAck.EAC.OneOrMoreValueOutOfRange));
            Assert.That(await Set(1, 60.5), Is.EqualTo(SecsAck.EAC.OneOrMoreValueOutOfRange));
            Assert.That(await Set(1, "many"), Is.EqualTo(SecsAck.EAC.OneOrMoreValueOutOfRange));
            Assert.That(await Set(1, new[] { 1, 2 }), Is.EqualTo(SecsAck.EAC.OneOrMoreValueOutOfRange));
            Assert.That(await Set(1, default), Is.EqualTo(SecsAck.EAC.OneOrMoreValueOutOfRange));

            Assert.That(await _client.Function.S2F13EquipmentConstantRequest(), Is.EqualTo(new Dictionary<SecsId, SecsValue> { [1] = 60, [2] = 1.25, [3] = "B" }));
        }

        [Test]
        public async Task Limits_Can_Not_Be_Bypassed()
        {
            var untyped = new EquipmentConstant { Id = 2, Min = 0, Max = 10 };
            var array = new EquipmentConstant { Id = 3, Value = new[] { 1, 2 }, Min = 0, Max = 10 };
            var text = new EquipmentConstant { Id = 4, Value = "5", Min = 0, Max = 10 };
            _server.Feature.Edit(f => f.EquipmentConstants.AddRange(new[] { untyped, array, text }));

            var rejected = new (SecsId Id, SecsValue Value)[]
            {
                (2, "many"), (2, 11), (2, default), (2, new[] { 1, 2 }), (2, SecsValue.L(99)),
                (3, new[] { 1, 99 }), (3, 99),
                (4, "11"), (4, "many"), (4, "NaN"),
            };
            foreach (var (id, value) in rejected)
            {
                var ack = await _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = id, Value = value } });
                Assert.That(ack, Is.EqualTo(SecsAck.EAC.OneOrMoreValueOutOfRange), $"{id} {value}");
            }

            // An array takes one element too, SECS-II sends it like a single value
            foreach (var (id, value) in new (SecsId, SecsValue)[] { (2, 10), (3, new[] { 3, 4 }), (3, 5), (4, "10") })
            {
                var ack = await _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = id, Value = value } });
                Assert.That(ack, Is.EqualTo(SecsAck.EAC.Ok), $"{id} {value}");
            }
        }

        [Test]
        public async Task List_Constant_Is_Returned_And_Duplicate_Ecid_Rejected()
        {
            var list = new EquipmentConstant { Id = 2, Name = "Pair", Value = SecsValue.L(1, "A") };
            _server.Feature.Edit(f => f.EquipmentConstants.Add(list));

            var values = await _client.Function.S2F13EquipmentConstantRequest(new SecsId[] { 2 });
            Assert.That(values, Contains.Key((SecsId)2));
            Assert.That(values[2], Is.EqualTo(SecsValue.L(1, "A")));

            var ack = await _client.Function.S2F15NewEquipmentConstantSend(new[]
            {
                new EquipmentConstant { Id = 1, Value = 60 },
                new EquipmentConstant { Id = 1, Value = 70 },
            });
            Assert.That(ack, Is.EqualTo(SecsAck.EAC.OneOrMoreValueOutOfRange));
        }
    }
}
