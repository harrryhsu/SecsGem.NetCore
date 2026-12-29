using SecsGem.NetCore.Test.Helper;

namespace SecsGem.NetCore.Test.Test
{
    public class TerminalTest : SecsGemTestBase
    {
        private TerminalText ServerText { get; set; }

        public override async Task Setup()
        {
            await base.Setup();

            _server.Feature.Edit(f => f.Terminals.Add(new Terminal
            {
                Id = 1,
                Name = "Test",
            }));

            Equipment.Target = new FakeEquipment
            {
                OnText = x =>
                {
                    ServerText = x;
                    return Answer(x);
                }
            };
            Host.Target = new FakeHost { OnText = x => x.Id == 2 ? SecsAck.ACKC10.NotAvailable : Answer(x) };
        }

        private static SecsAck.ACKC10 Answer(TerminalText text) => text.Lines[0] == "Accepted" ? SecsAck.ACKC10.Accepted : SecsAck.ACKC10.WillNotBeDisplayed;

        [Test]
        public async Task Terminal_Display_Response()
        {
            Assert.That(await _client.Function.S10F3TerminalDisplaySingle(1, "Accepted"), Is.EqualTo(SecsAck.ACKC10.Accepted));
            Assert.That(await _client.Function.S10F3TerminalDisplaySingle(2, "Accepted"), Is.EqualTo(SecsAck.ACKC10.NotAvailable));
            Assert.That(await _client.Function.S10F3TerminalDisplaySingle(1, "WillNotBeDisplayed"), Is.EqualTo(SecsAck.ACKC10.WillNotBeDisplayed));

            var texts = new List<string> { "Accepted", "Test" };
            Assert.That(await _client.Function.S10F5TerminalDisplayMultiBlock(1, texts), Is.EqualTo(SecsAck.ACKC10.Accepted));
            Assert.That(ServerText.Lines, Is.EquivalentTo(texts));

            Assert.That(await _client.Function.S10F9Broadcast("Accepted"), Is.EqualTo(SecsAck.ACKC10.Accepted));
            Assert.That(ServerText.IsBroadcast, Is.True);

            Assert.That(await _server.Function.S10F1TerminalRequest(1, "Accepted"), Is.EqualTo(SecsAck.ACKC10.Accepted));
            Assert.That(await _server.Function.S10F1TerminalRequest(2, "Accepted"), Is.EqualTo(SecsAck.ACKC10.NotAvailable));
            Assert.That(await _server.Function.S10F1TerminalRequest(1, "WillNotBeDisplayed"), Is.EqualTo(SecsAck.ACKC10.WillNotBeDisplayed));
        }
    }
}
