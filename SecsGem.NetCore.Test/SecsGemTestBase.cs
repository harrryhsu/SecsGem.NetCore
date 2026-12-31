using SecsGem.NetCore.Test.Helper;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

[assembly: LevelOfParallelism(12)]

namespace SecsGem.NetCore.Test
{
    [NonParallelizable]
    [TestFixture]
    public class SecsGemTestBase
    {
        protected SecsGemClient _client;

        protected SecsGemServer _server;

        /// <summary>
        /// Given to the server and the client, a test sets Target to swap what they call
        /// </summary>
        protected Proxy<ISecsGemEquipment> Equipment { get; private set; }

        protected Proxy<ISecsGemHost> Host { get; private set; }

        /// <summary>
        /// Free port picked once per run, a fixed one may be in use on the machine
        /// </summary>
        protected static readonly IPEndPoint Target = GetFreeEndPoint();

        protected virtual int MaxRunningHandlers => 64;

        private static IPEndPoint GetFreeEndPoint()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var endpoint = (IPEndPoint)listener.LocalEndpoint;
            listener.Stop();
            return endpoint;
        }

        [SetUp]
        public virtual async Task Setup()
        {
            NewProxies();
            var target = Target;
            _client = new(new SecsGemOption
            {
                Target = target,
                Logger = new TestLogger("Client"),
            }, Host.Self);

            _server = new(new SecsGemOption
            {
                Target = target,
                MaxRunningHandlers = MaxRunningHandlers,
                Logger = new TestLogger("Server")
            }, Equipment.Self);

            await _server.StartAsync();
            await _client.ConnectAsync();

            await AssertEx.DoesNotThrowAsync(async () =>
            {
                await _client.State.WaitForConnection(GemConnectionState.Communicating);
                await _server.State.WaitForConnection(GemConnectionState.Communicating);
            });

            await AfterSetup();
        }

        /// <summary>
        /// Fresh per test, the fixture is shared by all of its tests
        /// </summary>
        protected void NewProxies()
        {
            Equipment = Proxy<ISecsGemEquipment>.Create(new NoEquipment());
            Host = Proxy<ISecsGemHost>.Create(new NoHost());
        }

        protected virtual async Task AfterSetup()
        {
            await _client.Function.S1F17RequestOnline();
        }

        [TearDown]
        public virtual async Task TearDown()
        {
            await _server.DisposeAsync();
            await _client.DisposeAsync();
        }

        [OneTimeSetUp]
        public void StartTest()
        {
            Trace.Listeners.Add(new ConsoleTraceListener());
        }

        [OneTimeTearDown]
        public void EndTest()
        {
            Trace.Flush();
        }
    }
}
