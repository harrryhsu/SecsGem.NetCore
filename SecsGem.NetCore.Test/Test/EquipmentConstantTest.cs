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

            ack = await _client.Function.S2F15NewEquipmentConstantSend(new List<EquipmentConstant> { new() { Id = 2, Value = 10 } });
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
            Assert.That(values, Is.EqualTo(new Dictionary<SecsId, object> { [EC.Id] = EC.Value, [7] = 70 }));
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

            var values = await _client.Function.S2F13EquipmentConstantRequest(new SecsId[] { 99, EC.Id });
            Assert.That(values, Is.EqualTo(new Dictionary<SecsId, object> { [EC.Id] = EC.Value }));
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

        [Test]
        public async Task Constant_Keeps_Its_Type()
        {
            var ratio = new EquipmentConstant { Id = 2, Name = "Ratio", Value = 0.5, Min = 0, Max = 1.5 };
            var recipe = new EquipmentConstant { Id = 3, Name = "Recipe", Value = "A" };
            _server.Feature.EquipmentConstants.AddRange(new[] { ratio, recipe });

            Task<SECS_RESPONSE.EAC> Set(SecsId id, object value) => _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = id, Value = value } });

            // The host may send another format, the constant keeps its own
            Assert.That(await Set(2, "1.25"), Is.EqualTo(SECS_RESPONSE.EAC.Ok));
            Assert.That(ratio.Value, Is.EqualTo(1.25).And.TypeOf<double>());
            Assert.That(await Set(1, 60L), Is.EqualTo(SECS_RESPONSE.EAC.Ok));
            Assert.That(EC.Value, Is.EqualTo(60).And.TypeOf<int>());
            Assert.That(await Set(3, "B"), Is.EqualTo(SECS_RESPONSE.EAC.Ok));

            Assert.That(await Set(2, 1.6), Is.EqualTo(SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange));
            Assert.That(await Set(2, double.NaN), Is.EqualTo(SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange));
            Assert.That(await Set(1, 60.5), Is.EqualTo(SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange));
            Assert.That(await Set(1, "many"), Is.EqualTo(SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange));
            Assert.That(await Set(1, new[] { 1, 2 }), Is.EqualTo(SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange));
            Assert.That(await Set(1, null), Is.EqualTo(SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange));

            Assert.That(await _client.Function.S2F13EquipmentConstantRequest(), Is.EqualTo(new Dictionary<SecsId, object> { [1] = 60, [2] = 1.25, [3] = "B" }));
        }

        [Test]
        public async Task Limits_Can_Not_Be_Bypassed()
        {
            var untyped = new EquipmentConstant { Id = 2, Min = 0, Max = 10 };
            var array = new EquipmentConstant { Id = 3, Value = new[] { 1, 2 }, Min = 0, Max = 10 };
            var text = new EquipmentConstant { Id = 4, Value = "5", Min = 0, Max = 10 };
            _server.Feature.EquipmentConstants.AddRange(new[] { untyped, array, text });

            var rejected = new (SecsId Id, object Value)[]
            {
                (2, "many"), (2, 11), (2, null), (2, new[] { 1, 2 }), (2, new object[] { 99 }),
                (3, new[] { 1, 99 }), (3, 5),
                (4, "11"), (4, "many"), (4, "NaN"),
            };
            foreach (var (id, value) in rejected)
            {
                var ack = await _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = id, Value = value } });
                Assert.That(ack, Is.EqualTo(SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange), $"{id} {value}");
            }

            foreach (var (id, value) in new (SecsId, object)[] { (2, 10), (3, new[] { 3, 4 }), (4, "10") })
            {
                var ack = await _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = id, Value = value } });
                Assert.That(ack, Is.EqualTo(SECS_RESPONSE.EAC.Ok), $"{id} {value}");
            }
        }
    }
}
