using SecsGem.NetCore.State;
using SecsGem.NetCore.Test.Helper;
using System.Collections.Concurrent;
using System.Net;

namespace SecsGem.NetCore.Test.E2E
{
    /// <summary>
    /// Our host against a Python equipment, the equipment checks that what we send is what the standard says
    /// </summary>
    [Category("E2E")]
    public abstract class ClientJourney
    {
        protected IPEndPoint _target;

        protected SecsGemClient _client;

        protected Peer _equipment;

        protected readonly ConcurrentQueue<string> _received = new();

        [SetUp]
        public async Task Setup()
        {
            _received.Clear();
            _target = Peer.GetFreeEndPoint();
            _equipment = await Peer.Start("equipment", _target.Port);
            await _equipment.Call("connect");
            _client = new(new SecsGemOption { Target = _target, T3 = 3000 });
            _client.Host = new FakeHost
            {
                OnEvent = x => _received.Enqueue($"event {x.Id} {string.Join(",", x.Reports.SelectMany(y => y.Variables).Select(y => y.Value))}"),
                OnAlarm = x => _received.Enqueue($"alarm {x.Id} {x.Active} {x.Code} {x.Description}"),
            };
            await Connect();
        }

        [TearDown]
        public async Task TearDown()
        {
            if (_client != null) await _client.DisposeAsync();
            _equipment?.Dispose();
        }

        protected async Task Connect()
        {
            for (var i = 0; ; i++)
            {
                try
                {
                    await _client.ConnectAsync();
                    break;
                }
                catch (Exception) when (i < 10)
                {
                    await Task.Delay(200);
                }
            }
            await _client.State.WaitForConnection(GemConnectionState.Communicating, 5000);
            Assert.That(await _client.Function.S1F17RequestOnline(), Is.True);
        }

        protected async Task<string> Received()
        {
            for (var i = 0; i < 30; i++)
            {
                if (_received.TryDequeue(out var res)) return res;
                await Task.Delay(100);
            }
            return null;
        }
    }
}
