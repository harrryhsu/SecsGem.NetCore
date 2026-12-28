using SecsGem.NetCore.Enum;

namespace SecsGem.NetCore.Test.E2E
{
    /// <summary>
    /// A process engineer rolls out new recipes: upload, check, replace, delete. The tool refuses a bad one,
    /// and when the operator edits one at the machine the host hears about it.
    /// </summary>
    public class EquipmentRecipeCampaignJourney : ServerJourney
    {
        protected override void Configure(SecsGemOption option) => option.StandardIdStart = 900000;

        private async Task Upload(string id, string body, string ack = "0")
        {
            Assert.That(await _host.Send(7, 1, $"{{\"PPID\":\"{id}\",\"LENGTH\":{body.Length}}}"), Is.EqualTo("[\"S7F2\",0]"));
            Assert.That(await _host.Send(7, 3, $"{{\"PPID\":\"{id}\",\"PPBODY\":\"{body}\"}}"), Is.EqualTo($"[\"S7F4\",{ack}]"));
        }

        [Test]
        public async Task Run()
        {
            // Only the tool knows what a good recipe is
            _equipment.OnProgram = (x, change) => change == ProcessProgramChange.Deleted || System.Text.Encoding.ASCII.GetString(x.Body).StartsWith("TEMP=")
                ? SECS_RESPONSE.ACKC7.Accept : SECS_RESPONSE.ACKC7.UnSupportedMode;
            await GoOnline();
            Assert.That(await _host.Send(7, 19), Is.EqualTo("[\"S7F20\",[\"OLD\"]]"));

            await Upload("OXIDE", "TEMP=900");
            await Upload("NITRIDE", "TEMP=750");
            await Upload("BROKEN", "garbage", "5");
            Assert.That(await _host.Send(7, 19), Is.EqualTo("[\"S7F20\",[\"OLD\",\"OXIDE\",\"NITRIDE\"]]"));

            // Known already, the host may still send a new version without asking
            Assert.That(await _host.Send(7, 1, "{\"PPID\":\"OXIDE\",\"LENGTH\":8}"), Is.EqualTo("[\"S7F2\",1]"));
            Assert.That(await _host.Send(7, 3, "{\"PPID\":\"OXIDE\",\"PPBODY\":\"TEMP=950\"}"), Is.EqualTo("[\"S7F4\",0]"));
            // Sent as ASCII, comes back as binary
            Assert.That(await _host.Send(7, 5, "\"OXIDE\""), Is.EqualTo("[\"S7F6\",{\"PPID\":\"OXIDE\",\"PPBODY\":[84,69,77,80,61,57,53,48]}]"));

            // Clean up, one that is not there is refused
            Assert.That(await _host.Send(7, 17, "[\"NITRIDE\"]"), Is.EqualTo("[\"S7F18\",0]"));
            Assert.That(await _host.Send(7, 17, "[\"NITRIDE\"]"), Is.EqualTo("[\"S7F18\",4]"));
            Assert.That(await _host.Send(7, 19), Is.EqualTo("[\"S7F20\",[\"OLD\",\"OXIDE\"]]"));

            // The operator changes a recipe at the machine
            var change = IdOf(GemEvent.ProcessProgramChange);
            await _host.Call("subscribe", change, new[] { IdOf(GemVariable.ProcessProgramName), IdOf(GemVariable.ProcessProgramStatus) }, change);
            _server.Function.ProcessProgramChanged("OXIDE", ProcessProgramChange.Edited);
            Assert.That(await EventsUntil("event"), Is.EqualTo($"[[\"event\",{change},{change},{{\"{IdOf(GemVariable.ProcessProgramName)}\":\"OXIDE\",\"{IdOf(GemVariable.ProcessProgramStatus)}\":2}}]]"));
        }
    }
}
