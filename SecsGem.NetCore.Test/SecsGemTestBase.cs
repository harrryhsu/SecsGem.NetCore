using SecsGem.NetCore.State.Client;
using SecsGem.NetCore.State.Server;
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
        /// Free port picked once per run, a fixed one may be in use on the machine
        /// </summary>
        protected static readonly IPEndPoint Target = GetFreeEndPoint();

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
            var target = Target;
            _client = new(new SecsGemOption
            {
                Debug = true,
                ActiveConnect = true,
                Target = target,
                Logger = (msg) => Console.WriteLine(DateTime.Now.ToString("ss:fff") + " Client " + msg),
            });

            _server = new(new SecsGemOption
            {
                Debug = true,
                StandardIdStart = null,
                Target = target,
                Logger = (msg) => Console.WriteLine(DateTime.Now.ToString("ss:fff") + " Server " + msg)
            });

            await _server.StartAsync();
            await _client.ConnectAsync();

            await AssertEx.DoesNotThrowAsync(async () =>
            {
                await _client.State.WaitForState(GemClientStateModel.ControlOffLine);
                await _server.State.WaitForState(GemServerStateModel.ControlOffLine);
            });

            await AfterSetup();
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