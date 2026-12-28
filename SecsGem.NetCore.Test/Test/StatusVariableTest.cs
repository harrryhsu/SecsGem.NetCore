using SecsGem.NetCore.Test.Helper;
using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Test.Test
{
    public class StatusVariableTest : SecsGemTestBase
    {
        private IStatusVariable SV => _server.Feature.StatusVariables[0];

        private static StatusVariable Create() => new()
        {
            Id = 1,
            Name = "Test",
            Unit = "/g",
            Value = "123",
        };

        public override async Task Setup()
        {
            await base.Setup();
            _server.Feature.Edit(f => f.StatusVariables.Add(Create()));
        }

        [Test]
        public async Task Get_Status_Variable()
        {
            var svs = await _client.Function.S1F11StatusVariableNamelistRequest();
            var values = await _client.Function.S1F3SelectedEquipmentStatusRequest(new SecsId[] { 1 });

            Assert.That(svs.Count(), Is.EqualTo(1));
            Assert.That(values.Count(), Is.EqualTo(1));

            var sv = svs.First();
            sv.Value = values[sv.Id];

            Assert.Multiple(() =>
            {
                Assert.That(sv.Id, Is.EqualTo(SV.Id));
                Assert.That(sv.Unit, Is.EqualTo(SV.Unit));
                Assert.That(sv.Name, Is.EqualTo(SV.Name));
                Assert.That(sv.Value, Is.EqualTo(SV.Value));
            });
        }

        [Test]
        public async Task Get_Status_Variable_Event_Callback()
        {
            _server.Equipment = new FakeEquipment
            {
                OnRead = variables =>
                {
                    foreach (var x in variables) x.Value = "200";
                }
            };

            var svs = await _client.Function.S1F11StatusVariableNamelistRequest();
            var values = await _client.Function.S1F3SelectedEquipmentStatusRequest(new SecsId[] { 1 });

            Assert.That(svs.Count(), Is.EqualTo(1));
            Assert.That(values.Count(), Is.EqualTo(1));

            var sv = svs.First();
            sv.Value = values[sv.Id];

            Assert.Multiple(() =>
            {
                Assert.That(sv.Id, Is.EqualTo(SV.Id));
                Assert.That(sv.Unit, Is.EqualTo(SV.Unit));
                Assert.That(sv.Name, Is.EqualTo(SV.Name));
                Assert.That(sv.Value, Is.EqualTo("200"));
            });
        }

        [Test]
        public async Task Get_All_Status_Variables_With_No_Id()
        {
            var values = await _client.Function.S1F3SelectedEquipmentStatusRequest(Array.Empty<SecsId>());
            Assert.That(values.Keys, Is.EqualTo(new SecsId[] { SV.Id }));
        }

        [Test]
        public async Task Value_Arrives_With_Its_Type()
        {
            foreach (var value in new object[] { 250u, -1.5, true, "text", new[] { 1, 2 }, null })
            {
                _server.Feature.Edit(f => f.StatusVariables[0].Value = value);
                var received = (await _client.Function.S1F3SelectedEquipmentStatusRequest(new[] { SV.Id }))[SV.Id];
                Assert.That(received, Is.EqualTo(value));
                Assert.That(received?.GetType(), Is.EqualTo(value?.GetType()));
            }
        }
    }
}
