using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State;
using SecsGem.NetCore.Test.Helper;
using System.Net;

namespace SecsGem.NetCore.Test.E2E
{
    /// <summary>
    /// Our equipment against a Python host, the host checks that what we send is what the standard says
    /// </summary>
    [Category("E2E")]
    public abstract class ServerJourney
    {
        protected IPEndPoint _target;

        protected SecsGemServer _server;

        protected Peer _host;

        protected FakeEquipment _equipment;

        /// <summary>
        /// SQLite file of the server, kept across Restart
        /// </summary>
        protected string _storage;

        /// <summary>
        /// Change the options of the server, also used by Restart
        /// </summary>
        protected virtual void Configure(SecsGemOption option) { }

        /// <summary>
        /// Add all standard items with ids from 900000
        /// </summary>
        protected virtual bool AddStandards => false;

        [SetUp]
        public async Task Setup()
        {
            _target = Peer.GetFreeEndPoint();
            _storage = Path.Combine(Path.GetTempPath(), $"secsgem-e2e-{Guid.NewGuid():N}.db");
            _host = await Peer.Start("host", _target.Port);
            await StartServer();
            await Reconnect();
        }

        [TearDown]
        public async Task TearDown()
        {
            _host?.Dispose();
            if (_server != null) await _server.DisposeAsync();
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            File.Delete(_storage);
        }

        private async Task StartServer()
        {
            var option = new SecsGemOption { Target = _target };
            Configure(option);
            var output = TestContext.Out;
            _equipment = new FakeEquipment { OnError = x => output.WriteLine($"server: {x}") };
            _server = new(option, _equipment);
            _equipment.Server = _server;

            _server.Feature.Edit(f =>
            {
                if (AddStandards) GemStandards.AddAll(f, 900000);
                f.Device.Model = "Tool";
                f.Device.Revision = "1.0";
                // Ids on purpose in the range of U1, U2 and U4, the host uses the smallest type that fits
                f.StatusVariables.Add(new StatusVariable { Id = 1, Name = "State", Unit = "", Value = "IDLE" });
                f.StatusVariables.Add(new StatusVariable { Id = 300, Name = "Temp", Unit = "\u00B0C", Value = 25.5 });
                f.StatusVariables.Add(new StatusVariable { Id = 70000, Name = "Far", Unit = "mm", Value = 3u });
                f.EquipmentConstants.Add(new EquipmentConstant { Id = 20, Name = "Speed", Min = 0, Max = 500, Default = 50, Value = 50, Unit = "rpm" });
                f.DataVariables.Add(new DataVariable { Id = "LOT", Name = "Lot id", Unit = "" });
                f.DataVariables.Add(new DataVariable { Id = "COUNT", Name = "Wafer count", Unit = "pcs" });
                f.DataVariables.Add(new DataVariable { Id = 1000, Name = "Pressure", Unit = "Pa" });
                f.CollectionEvents.Add(new CollectionEvent { Id = 100, Name = "Started", DataVariables = { "LOT" } });
                f.Alarms.Add(new Alarm { Id = 7, Description = "Chamber too hot" });
                f.Commands.Add(new Command { Name = "START" });
                f.Terminals.Add(new Terminal { Id = 1, Name = "Main" });
                f.ProcessPrograms.Add(new ProcessProgram { Id = "OLD", Body = new byte[] { 1, 2 } });
            });

            await _server.StartAsync();
        }

        /// <summary>
        /// The equipment process stops and starts again with the same storage, the host stays and reconnects
        /// </summary>
        protected async Task Restart()
        {
            await _host.Call("disconnect");
            await _server.DisposeAsync();
            await StartServer();
            await Reconnect();
        }

        protected async Task Reconnect()
        {
            await _host.Call("connect");
            Assert.That(await _host.Call("wait_communicating"), Is.EqualTo("true"));
        }

        protected async Task Disconnect()
        {
            await _host.Call("disconnect");
            await _server.State.WaitForConnection(GemConnectionState.Disconnected, 3000);
        }

        protected async Task GoOnline() => Assert.That(await _host.Send(1, 17), Is.EqualTo("[\"S1F18\",0]"));

        /// <summary>
        /// Already online, a lost connection does not change that
        /// </summary>
        protected async Task StillOnline() => Assert.That(await _host.Send(1, 17), Is.EqualTo("[\"S1F18\",2]"));

        /// <summary>
        /// Everything the host received until it contains all of the texts
        /// </summary>
        protected async Task<string> EventsUntil(params string[] texts)
        {
            var events = "";
            for (var i = 0; i < 20 && !texts.All(events.Contains); i++) events += await _host.Events();
            return events.Replace("][", ",");
        }

        /// <summary>
        /// The host picked up everything that was spooled, events go out directly again
        /// </summary>
        protected async Task AssertSpoolInactive()
        {
            for (var i = 0; i < 30 && _server.Spool.Active; i++) await Task.Delay(50);
            Assert.That(_server.Spool.Active, Is.False);
        }

        // As a number, the host would send a text id as text
        protected uint IdOf(GemEvent standard) => uint.Parse(_server.Feature.IdOf(standard).ToString());

        protected uint IdOf(GemVariable standard) => uint.Parse(_server.Feature.IdOf(standard).ToString());

        protected Task<bool> Event(SecsId id, SecsValue lot) => _server.Function.S6F11EventReportSend(id, new Dictionary<SecsId, SecsValue> { ["LOT"] = lot });
    }
}
