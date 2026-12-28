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
        public async Task Denied_State_Change()
        {
            _server.OnEvent += async (sender, evt) =>
            {
                if (evt is SecsGemServerStateChangeEvent e)
                {
                    if (e.Trigger == GemServerStateTrigger.GoOnline)
                    {
                        e.Accept = false;
                    }
                }
            };

            var success = await _client.Function.S1F17RequestOnline();

            Assert.Multiple(() =>
            {
                Assert.That(success, Is.False);
                Assert.That(_server.State.Current, Is.EqualTo(GemServerStateModel.ControlOffLine));
            });
        }

        [Test]
        public async Task Force_State_Change()
        {
            _server.OnEvent += async (sender, evt) =>
            {
                if (evt is SecsGemServerStateChangeEvent e)
                {
                    if (e.Trigger == GemServerStateTrigger.GoOnline)
                    {
                        e.Accept = false;
                    }
                }
            };

            var success = await _server.State.TriggerAsync(GemServerStateTrigger.GoOnline, true);

            Assert.Multiple(() =>
            {
                Assert.That(success, Is.True);
                Assert.That(_server.State.Current, Is.EqualTo(GemServerStateModel.ControlOnlineRemote));
            });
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
