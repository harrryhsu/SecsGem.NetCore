using Secs4Net;
using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.State.Server;

namespace SecsGem.NetCore.Test.Test
{
    public class StateTransitionTest : SecsGemTestBase
    {
        protected override async Task AfterSetup()
        {
        }

        [Test]
        public async Task Allowed_State_Change()
        {
            var success = await _client.Function.S1F17RequestOnline();

            Assert.Multiple(() =>
            {
                Assert.That(success, Is.True);
                Assert.That(_server.State.Current, Is.EqualTo(GemServerStateModel.ControlOnlineRemote));
            });
        }

        [Test]
        public async Task State_Change_Is_Reported_After_It_Happened()
        {
            var events = new List<string>();
            _server.OnEvent += (_, evt) =>
            {
                if (evt is SecsGemServerStateChangeEvent e)
                {
                    Assert.That(_server.State.Current, Is.EqualTo(e.NewState));
                    events.Add($"{e.OldState} > {e.NewState}");
                    // Not a way to refuse it
                    throw new Exception("Handler failed");
                }
                return Task.CompletedTask;
            };

            Assert.That(await _client.Function.S1F17RequestOnline());
            await _server.Function.GoOffline();
            // Nothing happens, so nothing is reported
            Assert.That(await _client.Function.S1F17RequestOnline(), Is.False);
            Assert.That(events, Is.EqualTo(new[] { "ControlOffLine > ControlOnlineRemote", "ControlOnlineRemote > ControlEquipmentOffLine" }));
        }

        [Test]
        public async Task Establish_Communication_Again()
        {
            // S1F13 is allowed at any time, a host sends it again after its own restart
            Assert.That(await _client.Function.S1F13EstablishCommunicationsRequest(), Is.True);
            Assert.That(await _server.Function.S1F13EstablishCommunicationRequest(), Is.True);
            Assert.That(_server.State.Current, Is.EqualTo(GemServerStateModel.ControlOffLine));
        }

        [Test]
        public async Task Request_Online_Again()
        {
            await _client.Function.S1F17RequestOnline();
            var reply = await _client.Function.Send(new SecsMessage(1, 17));
            Assert.That(reply.SecsItem.FirstValue<byte>(), Is.EqualTo(2));
            Assert.That(await _client.Function.S1F17RequestOnline(), Is.True);
        }
    }
}
