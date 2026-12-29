using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Test.E2E
{
    /// <summary>
    /// The host meets a tool it knows nothing about: it asks for every variable and constant by name, and runs a lot
    /// with a report built only from what it found
    /// </summary>
    public class HostDiscoveryJourney : ClientJourney
    {
        [Test]
        public async Task Run()
        {
            await _client.Function.S1F13EstablishCommunicationsRequest();
            Assert.That(_client.Device.Model, Is.EqualTo("PyTool"));

            // Empty lists mean all of them
            var variables = await _client.Function.S1F11StatusVariableNamelistRequest(Array.Empty<SecsId>());
            Assert.That(variables.Select(x => x.Name), Does.Contain("State").And.Contain("Temperature"));
            var temperature = variables.Single(x => x.Name == "Temperature");
            Assert.That(temperature.Unit, Is.EqualTo("C"));
            var constants = await _client.Function.S2F29EquipmentConstantNamelistRequest(Array.Empty<SecsId>());
            var speed = constants.Single(x => x.Name == "Speed");
            Assert.That($"{speed.Min} {speed.Max} {speed.Default}", Is.EqualTo("0 500 50"));
            var values = await _client.Function.S1F3SelectedEquipmentStatusRequest(new[] { temperature.Id });
            Assert.That(values[temperature.Id].ToUInt32(), Is.EqualTo(250u));

            // Not the constant, secsgem takes only status and data variables in a report
            var report = new CollectionReport { Id = 1, Variables = new() { new() { Id = temperature.Id }, new() { Id = "LOT" } } };
            Assert.That(await _client.Function.S2F33DefineReport(1, new[] { report }), Is.EqualTo(SECS_RESPONSE.DRACK.Ok));
            Assert.That(await _client.Function.S2F35LinkEventReport(1, new[] { new CollectionEvent { Id = 100, CollectionReports = new() { report.Id } } }), Is.EqualTo(SECS_RESPONSE.LRACK.Ok));
            Assert.That(await _client.Function.S2F37EnableDisableEventReport(true, new SecsId[] { 100 }), Is.True);

            Assert.That((await _client.Function.S2F41HostCommandSend("START", new() { ["LOT"] = "LOT-5" })).Code, Is.EqualTo(SECS_RESPONSE.HCACK.AsyncCompletion));
            Assert.That(await Received(), Is.EqualTo("event 100 250,LOT-5"));
        }
    }
}
