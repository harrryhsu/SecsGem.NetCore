![GitHub Actions Workflow Status](https://img.shields.io/github/actions/workflow/status/harrryhsu/SecsGem.NetCore/docker-image.yml)  [![NuGet Downloads](https://img.shields.io/nuget/dt/SecsGem.NetCore)](https://www.nuget.org/packages/SecsGem.NetCore)

# SecsGem.NetCore

Just a naive implementation of certain SecsGem function, HSMS and SECS-II are handled by [secs4net](https://github.com/mkjeff/secs4net).

Requires .NET 8.

## Upgrading from 1.x

- `HsmsMessage` and the `DataItem` classes are replaced by `SecsMessage` and `Item` from secs4net, e.g. `new U4DataItem(1)` is now `Item.U4(1)`, `GetU4()` is now `FirstValue<uint>()`
- Handlers reply with `Context.ReplyAsync(item)`, stream and function are filled in, and nothing is sent if the sender did not ask for a reply
- `SecsGemTransactionException.HsmsMessage` is now `SecsMessage`, `HsmsErrorCode` moved to `SecsGem.NetCore.Enum`
- `SecsGemOption.T8` is removed, secs4net does not enforce it
- `S6F11EventReportSend` does nothing for a disabled collection event, set `Enabled = true` or let the host enable it with S2F37
- Times (S2F18, S2F31, S5F9) are sent as `yyyy-MM-ddTHH:mm:ss.fffzzz`, the old format was longer than the 32 characters allowed
- S1F3 is refused while offline like the other read functions
- Values of status variables, data variables, equipment constants and command parameters are `object` and sent in the format of their type, e.g. `Value = 250` is I4, `250u` is U4, `25.5` is F8, `"250"` is text as before. The client returns them the same way
- S2F15 converts to the type of the current `Value` or `Default` of the constant, so set one of them. Values that do not fit are rejected
- Ids of variables, collection events, reports and alarms are `SecsId`, a number or text: `Id = 1000` is sent as U4, `Id = "LOT"` as text. `DataVariable.Id = "1000"` is now sent as text, use `1000`. SECS-II allows text ids but GEM hosts may not accept them, prefer numbers
- Client functions take and return `SecsId`, e.g. `new SecsId[] { 1, 2 }` instead of `new uint[] { 1, 2 }`
- Status variables, data variables and equipment constants share one id space, adding an id that is already used throws. Alarms, collection events and reports have to be unique in their own list. Ids can not be changed after creation
- `CollectionReport.DataVariables` is now `Variables`, a report can also contain status variables and equipment constants
- `StartAsync` throws if the `Init` handler throws, before the error was only logged.
- `S5F1AlarmReportSend(id, false)` clears an alarm, see `Alarm.Active`. S5F5 reports if an alarm is set and not if it is enabled, `S5F5ListAlarmsRequest` sends S5F7 for that
- S7F1 only grants the upload, the process program exists after S7F3
- Text is sent as UTF-8, set `SecsGemOption.TextEncoding` if the other side uses something else
- `Function.Select` and `Function.Deselect` are removed, select is automatic and secs4net does not support deselect
- `TcpBufferSize` is now the socket receive buffer and defaults to 65536, remove an explicit 4096 since it makes large messages very slow on Linux
- `ISecsGemServerEventHandler` only has what the equipment has to know or decide, and every method is optional. `DataChange` is gone since the library keeps the settings, use `SecsGemServer.OnEvent` for `Message`, `OrphanMessage` and the connection steps of `StateChange`
- `GetDataVariable` and the other Get events are not triggered if there is nothing to ask for, or for ids the equipment does not have
- The variables and events GEM requires are added with ids from 900001, see [Standard variables and events](#standard-variables-and-events)
- `GoOnlineLocal` and `GoOnlineRemote` also work while offline, they ask the host with S1F1 first. `GoOffline` is new
- `S5F1AlarmReportSend` also sends the collection event of the alarm if the host enabled it
- A command or process program is refused if its event handler throws, before it was acknowledged
- An unknown stream is answered with S9F3 instead of S9F5
- Messages with a device id other than `SecsGemOption.DeviceId` (default 0) are rejected with S9F1

Only the below feature is supported and not all function of the below feature is implemented.

    Alarms
    CollectionEvents
    CollectionReports
    Commands
    DataVariables
    EquipmentConstants
    StatusVariables
    ProcessPrograms
    Control states, operator and host
    Spooling
    Trace data

Not supported: limits monitoring, S9F11, process program transfer started by the equipment, enhanced process programs.

## SecsGemServer Usage

The library was designed to be used with Asp.NetCore Web Application.

    var builder = WebApplication.CreateBuilder(args);
    builder.Services.AddSecsGem(option =>
    {
        option.Target = new IPEndPoint(IPAddress.Any, 5000);
        // GEM requires to keep what the host configured, without a file it is lost on restart
        option.StoragePath = "secsgem.db";
    });
    var app = builder.Build();
    app.UseSecsGem<CustomSecsGemHandler>();
    app.Run();

However it is also possible to access it by directly creating an instance, you will have to handle event category manually.

    var secsgem = new SecsGemServer(new SecsGemOption { Target = new(IPAddress.Any, 5000) });
    secsgem.OnEvent += async (sender, evt) =>
    {
    };
    await secsgem.StartAsync();

The UseSecsGem expect to find a service that implemented ISecsGemServerEventHandler from service provider, and create a new scope for each event.

The event handler will define all interation the equipment needed to operate SecsGem protocol. Every method is optional, implement what applies to the equipment.

    public class CustomSecsGemHandler : ISecsGemServerEventHandler
    {
        private readonly SecsGemServer _kernel;

        public CustomSecsGemHandler(SecsGemServer kernel)
        {
            _kernel = kernel;
        }

        /// <summary>
        /// On SecsGem server start for initializing features and equipment data
        /// </summary>
        /// <param name="evt"></param>
        public async Task Init(SecsGemInitEvent evt)
        {
            _kernel.Feature.Device.Model = "Test Model";
            _kernel.Feature.Device.Revision = "Test Revision";
            _kernel.Feature.StatusVariables.Add(new StatusVariable { Id = 1, Name = "Test SV 1", Unit = "Test Unit 1" });
            _kernel.Feature.StatusVariables.Add(new StatusVariable { Id = 2, Name = "Test SV 2", Unit = "Test Unit 2" });
            _kernel.Feature.EquipmentConstants.Add(new EquipmentConstant { Id = 3, Name = "Test EC 1", Unit = "Test Unit 1", Min = 0, Max = 1000, Default = 0 });
            _kernel.Feature.DataVariables.Add(new DataVariable { Id = 4, Description = "Test DV 1", Unit = "Test Unit 1" });
            _kernel.Feature.Commands.Add(new Command { Name = "START", Description = "Start Production", });
            _kernel.Feature.Alarms.Add(new Alarm { Id = 1, Description = "Test Alarm", Enabled = false });
            _kernel.Feature.CollectionEvents.Add(new CollectionEvent { Id = 1, Name = "Test CE 1", Enabled = true });
            _kernel.Feature.Terminals.Add(new Terminal { Id = 1, Name = "Main Display" });
        }

        /// <summary>
        /// On SecsGem server stop
        /// </summary>
        /// <param name="evt"></param>
        public async Task Stop(SecsGemStopEvent evt)
        {
        }

        /// <summary>
        /// Request to populate Status Variables in evt.Params
        /// Triggered by S1F3, traces and reports that contain them
        /// </summary>
        /// <param name="evt"></param>
        public async Task GetStatusVariable(SecsGemGetStatusVariableEvent evt)
        {
        }

        /// <summary>
        /// Request to populate Data Variables in evt.Params
        /// Triggered by reports that contain them
        /// </summary>
        /// <param name="evt"></param>
        public async Task GetDataVariable(SecsGemGetDataVariableEvent evt)
        {
        }

        /// <summary>
        /// Request to populate Equipment Constants in evt.Params
        /// Triggered by S2F13 and reports that contain them
        /// </summary>
        /// <param name="evt"></param>
        public async Task GetEquipmentConstant(SecsGemGetEquipmentConstantEvent evt)
        {
        }

        /// <summary>
        /// Apply the new values in evt.Params, Triggered by S2F15 and on start with the values kept from the last run
        /// </summary>
        /// <param name="evt"></param>
        public async Task SetEquipmentConstant(SecsGemSetEquipmentConstantEvent evt)
        {
        }

        /// <summary>
        /// Command execute, Triggered by S2F41 and S2F49
        /// </summary>
        /// <param name="evt"></param>
        public async Task CommandExecute(SecsGemCommandExecuteEvent evt)
        {
            Console.WriteLine($"Command Execute: {evt.Cmd.Name}");
            evt.Return = SECS_RESPONSE.HCACK.Ok;
        }

        /// <summary>
        /// Request for displaying message on terminal
        /// Triggered by S10F3/S10F5/S10F9
        /// </summary>
        /// <param name="evt"></param>
        public async Task TerminalDisplay(SecsGemTerminalDisplayEvent evt)
        {
            evt.Return = SECS_RESPONSE.ACKC10.Accepted;
        }

        /// <summary>
        /// Triggered when the host connects, disconnects, or the equipment goes online or offline,
        /// set evt.Accept to false will cancel the transition,
        /// if evt.Force is true, the evt.Accept has no effect, the message become notification only
        /// </summary>
        /// <param name="evt"></param>
        public async Task StateChange(SecsGemServerStateChangeEvent evt)
        {
        }

        /// <summary>
        /// Error event for any SecsGem or HSMS exception
        /// </summary>
        /// <param name="evt"></param>
        public async Task Error(SecsGemErrorEvent evt)
        {
            Console.WriteLine($"SecsGem Error: {evt.Message} {evt.Exception}");
        }

        /// <summary>
        /// Set time request, Triggered by S2F31
        /// </summary>
        /// <param name="evt"></param>
        public async Task SetTime(SecsGemSetTimeEvent evt)
        {
        }

        /// <summary>
        /// The host sent or deleted a process program, set evt.Return to refuse it, Triggered by S7F3 and S7F17
        /// </summary>
        /// <param name="evt"></param>
        public async Task ProcessProgram(SecsGemProcessProgramEvent evt)
        {
        }
    }

### Standard variables and events

GEM requires some variables and collection events, the library adds them after `Init` and keeps their values, the equipment is never asked for them. See `GemVariable` and `GemEvent` for the list. Their ids start at `SecsGemOption.StandardIdStart` (900000), e.g. `ControlState` is 900002. To use your own id define it yourself, set `StandardIdStart = null` to not have the others:

    _kernel.Feature.StatusVariables.Add(new StatusVariable { Id = 5, Name = "ControlState", Standard = GemVariable.ControlState });

What the library can not know has to be reported by the equipment:

    // Idle, executing and so on, the numbers are up to you
    _kernel.Function.SetProcessState(4);

    // The operator did something on the screen
    _kernel.Function.SetEquipmentConstant(3, 50);
    _kernel.Function.ProcessProgramChanged("RECIPE1", ProcessProgramChange.Edited);
    _kernel.Function.MessageRecognized();
    await _kernel.Function.GoOnlineRemote();
    await _kernel.Function.GoOnlineLocal();
    await _kernel.Function.GoOffline();

### Storage

With `SecsGemOption.StoragePath` reports, links, enabled events and alarms, equipment constants, spool settings, traces and spooled messages are kept in a SQLite file. They are restored after `Init` and win over what `Init` set, delete the file to start over. Only the parts that were changed are stored. Process programs are not stored, save them in `ProcessProgram` and add them in `Init`.

### Spooling

If the host turned it on with S2F43, `S5F1`, `S5F9`, `S6F1` and `S6F11` are kept while the connection is lost instead of throwing, until the host asks for them with S6F23. `SpoolMax`, `SpoolMaxBytes` and `SpoolOverwrite` set the limit.

SecsGem.Function provides active methods that you can use to send event to host, the method will throw if there is a tcp error or invalid state.

All function's spec and naming are from [Hume software](http://www.hume.com/secs/)

    /// <summary>
    /// S1F13 Establish communication to transition into control offline state
    /// </summary>
    /// <returns>If state transition succeeded</returns>
    public async Task<bool> S1F13EstablishCommunicationRequest(CancellationToken ct = default);

    /// <summary>
    /// S5F1 Trigger alarm, message is only sent if kernel state is readable and alarm is enabled
    /// </summary>
    Task S5F1AlarmReportSend(SecsId id, CancellationToken ct = default);
    Task S5F1AlarmReportSend(SecsId id, bool active, CancellationToken ct = default);

    /// <summary>
    /// S10F1 Send single line terminal display
    /// </summary>
    /// <returns>Terminal display result</returns>
    public async Task<SECS_RESPONSE.ACKC10> S10F1TerminalRequest(byte id, string text, CancellationToken ct = default);

    /// <summary>
    /// S6F11 Send collection event, message is only sent if the event is enabled, the Get events of the variables in the linked reports are triggered to populate them
    /// </summary>
    public async Task S6F11EventReportSend(SecsId id, CancellationToken ct = default);

    /// <summary>
    /// S5F9 Notify host of an equipment exception
    /// </summary>
    Task<bool> S5F9ExceptionPostNotify(string id, Exception ex, string recoveryMessage, DateTime timestamp = default, CancellationToken ct = default);
    Task<bool> S5F9ExceptionPostNotify(string id, string type, string message, string recoveryMessage, DateTime timestamp = default, CancellationToken ct = default);

    /// <summary>
    /// Disconnect immediately
    /// </summary>
    public Task Separate();

    /// <summary>
    /// The operator selects remote or local control, goes online if the host answers S1F1
    /// </summary>
    /// <returns>If the equipment is in that state</returns>
    public Task<bool> GoOnlineRemote();
    public Task<bool> GoOnlineLocal();

    /// <summary>
    /// The operator takes the equipment offline, the host can not bring it online again, not even with a new connection.
    /// Not kept if the process stops, InitialControlState decides then
    /// </summary>
    public Task<bool> GoOffline();

    /// <summary>
    /// Send user provided message to host
    /// </summary>
    /// <returns>Reply, or null if the message does not expect one</returns>
    public Task<SecsMessage> Send(SecsMessage message, CancellationToken ct = default);

## SecsGemClient Usage

Client interface is developed for testing purpose, but the actual usage is also supported, all client function is in SecsGemClient.Function

    await using var client = new SecsGemClient(new SecsGemOption
    {
        // Network target
        Target = new IPEndPoint(IPAddress.Parse(ip), port),
        // Device id, has to match the equipment
        DeviceId = 0,
        // Encoding of text, applies to the whole process
        TextEncoding = Encoding.UTF8,
        // Tcp receive buffer size, does not limit the message size
        TcpBufferSize = 65536,
        // Enable debug log through Logger 
        Debug = false,
        // If client should initiate S1F13
        // Can also be initialted by calling SecsGemClient.Function.CommunicationEstablish 
        ActiveConnect = true, 
        // Debug logger
        Logger = (msg) => Console.WriteLine(msg),
        // Default message timeout
        T3 = 3000,
        // Control message (select, link test) reply timeout
        T6 = 5000,
        // Not selected timeout
        T7 = 3000,
    });

     _client.OnEvent += async (sender, evt) =>
    {
        if (evt is SecsGemAlarmEvent nevt)
        {
            // Alarm nevt.Alarm triggered
        }
    };

    var ecs = await client.Function.S2F29EquipmentConstantNamelistRequest();

## Message handler override

Message that is not handled by the default handler included in the package can be handled with `SecsGemServer.OnEvent`

    _kernel.OnEvent += async (sender, e) =>
    {
        if (e is SecsGemServerOrphanMessageEvent evt && evt.Context.Message.S == 11 && evt.Context.Message.F == 1)
        {
            await evt.Context.ReplyAsync(Item.B(1));
        }
    };

Or an additional handler can be registered to the kernel

    [SecsGemStream(1, 1)]
    [SecsGemFunctionType(SecsGemFunctionType.Communication)]
    public class SecsGemServerHandlerS1F1Override : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            await Context.ReplyAsync(Item.B(1));
        }
    }

    _server.Handler.Register<SecsGemServerHandlerS1F1Override>();

## Tests

```bash
pip install -r SecsGem.NetCore.Test/E2E/requirements.txt
dotnet test
```

The tests in `SecsGem.NetCore.Test/E2E` run our server and client against [secsgem](https://github.com/bparzella/secsgem), an independent Python implementation:

- `ServerE2ETest`: Python host, every message on its own, a production run, and a host that crashes and comes back
- `ClientE2ETest`: Python equipment, the same from the other side

They are skipped without the package. Set `SECSGEM_PYTHON` to use another interpreter, a missing package is then a failure. `docker build .` runs everything.
