using SecsGem.NetCore.Test.Helper;
using Secs4Net;
using SecsGem.NetCore.State;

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
                Assert.That(_server.State.Control, Is.EqualTo(GemControlState.OnlineRemote));
            });
        }

        [Test]
        public async Task State_Change_Is_Reported_After_It_Happened()
        {
            var events = new List<string>();
            _server.Equipment = new FakeEquipment
            {
                OnControl = (from, to) =>
                {
                    Assert.That(_server.State.Control, Is.EqualTo(to));
                    events.Add($"{from} > {to}");
                    // Not a way to refuse it
                    throw new Exception("Handler failed");
                }
            };

            Assert.That(await _client.Function.S1F17RequestOnline());
            await _server.Function.GoOffline();
            // Nothing happens, so nothing is reported
            Assert.That(await _client.Function.S1F17RequestOnline(), Is.False);
            Assert.That(events, Is.EqualTo(new[] { "HostOffline > OnlineRemote", "OnlineRemote > EquipmentOffline" }));
        }

        [Test]
        public async Task Establish_Communication_Again()
        {
            // S1F13 is allowed at any time, a host sends it again after its own restart
            Assert.That(await _client.Function.S1F13EstablishCommunicationsRequest(), Is.True);
            Assert.That(await _server.Function.S1F13EstablishCommunicationRequest(), Is.True);
            Assert.That(_server.State.Control, Is.EqualTo(GemControlState.HostOffline));
        }

        [Test]
        public async Task Request_Online_Again()
        {
            await _client.Function.S1F17RequestOnline();
            var reply = await _client.Function.Send(new SecsMessage(1, 17));
            Assert.That(reply.SecsItem.FirstValue<byte>(), Is.EqualTo(2));
            Assert.That(await _client.Function.S1F17RequestOnline(), Is.True);
        }

        /// <summary>
        /// secs4net reports Selected while the server already communicates: start over with a new connection.
        /// Not reachable from the wire, so the link state is injected.
        /// </summary>
        [Test]
        public async Task Unexpected_Selected_Drops_The_Connection()
        {
            var errors = new List<string>();
            _server.Equipment = new FakeEquipment { OnError = x => { lock (errors) errors.Add(x.Message); } };

            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var link = typeof(SecsGemPeer<ISecsGemEquipment>).GetField("_link", flags).GetValue(_server);
            var handle = typeof(SecsGemServer).GetMethod("HandleLinkState", flags);
            await (Task)handle.Invoke(_server, new[] { link, SecsGem.NetCore.Connection.HsmsLinkState.Selected });

            await _client.State.WaitForConnection(GemConnectionState.Disconnected, 3000);
            await _server.State.WaitForConnection(GemConnectionState.Disconnected, 3000);
            lock (errors) Assert.That(errors, Has.Some.Contains("Selected while Communicating"));

            // Listens again
            await Task.Delay(200);
            await _client.ConnectAsync();
            await _server.State.WaitForConnection(GemConnectionState.Communicating, 3000);
        }
    }
}
