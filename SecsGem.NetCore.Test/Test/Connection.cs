using SecsGem.NetCore.Error;
using SecsGem.NetCore.State.Client;
using SecsGem.NetCore.State.Server;
using SecsGem.NetCore.Test.Helper;

namespace SecsGem.NetCore.Test.Test
{
    public class Connection : SecsGemTestBase
    {
        public override async Task Setup()
        {
        }

        private async Task Init()
        {
            var target = Target;
            _client = new(new SecsGemOption
            {
                Debug = true,
                Target = target,
                Logger = (msg) => Console.WriteLine(DateTime.Now.ToString("ss:fff") + " Client " + msg),
            });

            _server = new(new SecsGemOption
            {
                Debug = true,
                Target = target,
                Logger = (msg) => Console.WriteLine(DateTime.Now.ToString("ss:fff") + " Server " + msg)
            });

            _server.Feature.Edit(f => f.Device.Model = "M");
            await _server.StartAsync();
            await _client.ConnectAsync();
        }

        [Test]
        public async Task Communication_Online()
        {
            await Init();
            await AssertEx.DoesNotThrowAsync(async () =>
            {
                await _client.State.WaitForState(GemClientStateModel.ControlOffLine);
                await _server.State.WaitForState(GemServerStateModel.ControlOffLine);
            });
        }

        [Test]
        public async Task Both_Sides_Establish_At_The_Same_Time()
        {
            await Init();
            var errors = new System.Collections.Concurrent.ConcurrentQueue<string>();
            _client.Host = new FakeHost { OnError = x => errors.Enqueue("client " + x.Message) };
            _server.Equipment = new FakeEquipment { OnError = x => errors.Enqueue("server " + x.Message) };

            for (var i = 0; i < 20; i++)
            {
                await _client.State.WaitForState(GemClientStateModel.ControlOffLine);
                await _server.State.WaitForState(GemServerStateModel.ControlOffLine);
                // Answered by both, so nothing is pending when the connection is closed
                Assert.That(await _client.Function.S1F13EstablishCommunicationsRequest(), Is.True);
                Assert.That(await _server.Function.S1F13EstablishCommunicationRequest(), Is.True);
                Assert.That(errors, Is.Empty);

                await _client.DisposeAsync();
                await _server.State.WaitForState(GemServerStateModel.Disconnected);
                await Task.Delay(100);
                errors.Clear();
                await _client.ConnectAsync();
            }
        }

        [Test]
        public async Task Connected_Means_Ready_To_Use()
        {
            await Init();
            Assert.That(_client.State.Current, Is.EqualTo(GemClientStateModel.ControlOffLine));
            Assert.That(_client.Device.Model, Is.EqualTo("M"));
            // Already there, so the timeout does not matter
            await _client.State.WaitForState(GemClientStateModel.ControlOffLine, 0);
            await AssertEx.ThrowAsync<TimeoutException>(() => _client.State.WaitForState(GemClientStateModel.ControlOnline, 50));
            Assert.That(await _client.Function.S1F17RequestOnline());
        }

        [Test]
        public async Task Client_Notices_When_The_Operator_Goes_Offline()
        {
            await Init();
            await _client.Function.S1F17RequestOnline();

            // Refused in local control too, but still online
            await _server.Function.GoOnlineLocal();
            await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _client.Function.S2F41HostCommandSend("START", new()));
            Assert.That(_client.State.Current, Is.EqualTo(GemClientStateModel.ControlOnline));

            await _server.Function.GoOffline();
            await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _client.Function.S2F41HostCommandSend("START", new()));
            Assert.That(_client.State.Current, Is.EqualTo(GemClientStateModel.ControlOffLine));

            await _server.Function.GoOnlineRemote();
            Assert.That(await _client.Function.S1F1AreYouOnline());
            Assert.That(_client.State.Current, Is.EqualTo(GemClientStateModel.ControlOnline));
        }

        [Test]
        public async Task Host_Never_Sends_Stream_9()
        {
            await Init();
            var ex = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _server.Function.Send(new Secs4Net.SecsMessage(99, 1)));
            Assert.That((ex.SecsMessage.S, ex.SecsMessage.F), Is.EqualTo((99, 0)));
        }

        [Test]
        public async Task Establishing_Twice_Is_Not_An_Error()
        {
            await Init();
            await _client.State.WaitForState(GemClientStateModel.ControlOffLine);
            await _server.State.WaitForState(GemServerStateModel.ControlOffLine);

            var errors = 0;
            _client.Host = new FakeHost { OnError = _ => errors++ };
            _server.Equipment = new FakeEquipment { OnError = _ => errors++ };
            Assert.That(await _client.State.TriggerAsync(GemClientStateTrigger.EstablishCommunication), Is.False);
            Assert.That(await _server.State.TriggerAsync(GemServerStateTrigger.EstablishCommunication), Is.False);
            Assert.That(errors, Is.Zero);
        }

        [Test]
        public async Task Connection_Dispose()
        {
            await Init();
            await AssertEx.DoesNotThrowAsync(async () =>
            {
                await _client.State.WaitForState(GemClientStateModel.ControlOffLine);
                await _server.State.WaitForState(GemServerStateModel.ControlOffLine);
            });
            await _client.Function.Separate();
            await AssertEx.DoesNotThrowAsync(async () =>
            {
                await _server.State.WaitForState(GemServerStateModel.Disconnected);
            });
        }

        [Test]
        public async Task Control_Online()
        {
            await Init();
            await AssertEx.DoesNotThrowAsync(async () =>
            {
                await _client.State.WaitForState(GemClientStateModel.ControlOffLine);
                await _server.State.WaitForState(GemServerStateModel.ControlOffLine);
            });
            var ack = await _client.Function.S1F17RequestOnline();
            Assert.Multiple(() =>
            {
                Assert.That(ack, Is.True);
                Assert.That(_client.State.Current, Is.EqualTo(GemClientStateModel.ControlOnline));
                Assert.That(_server.State.Current, Is.EqualTo(GemServerStateModel.ControlOnlineRemote));
            });
        }

        [Test]
        public async Task Reconnect()
        {
            await Init();
            await AssertEx.DoesNotThrowAsync(async () =>
            {
                await _client.State.WaitForState(GemClientStateModel.ControlOffLine);
                await _server.State.WaitForState(GemServerStateModel.ControlOffLine);
            });

            await _client.DisposeAsync();

            await AssertEx.DoesNotThrowAsync(async () =>
            {
                await _client.State.WaitForState(GemClientStateModel.Disconnected);
                await _server.State.WaitForState(GemServerStateModel.Disconnected);
            });

            await AssertEx.ThrowAsync<SecsGemConnectionException>(async () =>
            {
                await _client.Function.S1F1AreYouOnline();
            });

            await _client.ConnectAsync();
            await AssertEx.DoesNotThrowAsync(async () =>
            {
                await _client.State.WaitForState(GemClientStateModel.ControlOffLine);
                await _server.State.WaitForState(GemServerStateModel.ControlOffLine);
            });

            Assert.That(await _client.Function.S1F1AreYouOnline(), Is.False);
        }
    }
}