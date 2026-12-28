![GitHub Actions Workflow Status](https://img.shields.io/github/actions/workflow/status/harrryhsu/SecsGem.NetCore/docker-image.yml)  [![NuGet Downloads](https://img.shields.io/nuget/dt/SecsGem.NetCore)](https://www.nuget.org/packages/SecsGem.NetCore)

# SecsGem.NetCore

Just a naive implementation of certain SecsGem function, HSMS and SECS-II are handled by [secs4net](https://github.com/mkjeff/secs4net).

Requires .NET 10.

## Upgrading from 1.x

- `HsmsMessage` and the `DataItem` classes are replaced by `SecsMessage` and `Item` from secs4net, e.g. `new U4DataItem(1)` is now `Item.U4(1)`, `GetU4()` is now `FirstValue<uint>()`
- Handlers reply with `Context.ReplyAsync(item)`, stream and function are filled in, and nothing is sent if the sender did not ask for a reply
- `SecsGemTransactionException.HsmsMessage` is now `SecsMessage`, `HsmsErrorCode` moved to `SecsGem.NetCore.Enum`
- `T3` and `T7` default to the 45 and 10 seconds of the standard instead of 1 second
- `ConnectAsync` returns once communication is established and not when TCP is connected. It throws if that takes longer than `T3`. Do not await it inside of a method of `ISecsGemHost`, start it with `Task.Run` there
- The client answers a message it does not know or can not read with SxF0, only the equipment sends stream 9
- ASP.NET Core is not needed anymore, `UseSecsGem` works on every `IHost`. A project that used ASP.NET Core only through this package has to reference it itself
- `SecsGemOption.T8` is removed, secs4net does not enforce it
- `SecsGemOption.ActiveConnect` is removed, both sides always send S1F13 once selected and repeat it until communication is established
- `S6F11EventReportSend`, `S5F1AlarmReportSend` and `S5F9ExceptionPostNotify` do not throw anymore if there is no host, they return if the host gets it, see [If the host is not there](#if-the-host-is-not-there). A disabled collection event is not sent either, set `Enabled = true` or let the host enable it with S2F37
- `SecsGemOption.Logger` is an `ILogger` and `Debug` is removed, messages are logged at the `Debug` level. Errors are always logged, before they were lost without `Debug` or `Error`
- `S2F41HostCommandSend` returns a `CommandResult` with the wrong parameters, the old value is its `Code`. `S2F43ResetSpooling` returns a `SpoolingResult`, `S5F3EnableDisableAlarmSend` if it was accepted, `S2F23TraceInitializeSend` a `TIAACK` and `S6F23RequestSpooledData` a `RSDA`
- Times (S2F18, S2F31, S5F9) are sent as `yyyy-MM-ddTHH:mm:ss.fffzzz`, the old format was longer than the 32 characters allowed. Set `SecsGemOption.TimeFormat` if the host needs 16 or 12 characters
- S1F3 is refused while offline like the other read functions
- Values of status variables, data variables, equipment constants and command parameters are `object` and sent in the format of their type, e.g. `Value = 250` is I4, `250u` is U4, `25.5` is F8, `"250"` is text as before. The client returns them the same way
- S2F15 converts to the type of the current `Value` or `Default` of the constant, so set one of them. Values that do not fit are rejected
- Ids of variables, collection events, reports and alarms are `SecsId`, a number or text: `Id = 1000` is sent as U4, `Id = "LOT"` as text. `DataVariable.Id = "1000"` is now sent as text, use `1000`. SECS-II allows text ids but GEM hosts may not accept them, prefer numbers
- Client functions take and return `SecsId`, e.g. `new SecsId[] { 1, 2 }` instead of `new uint[] { 1, 2 }`
- Status variables, data variables and equipment constants share one id space, adding an id that is already used throws. Alarms, collection events and reports have to be unique in their own list. Ids can not be changed after creation
- `CollectionReport.DataVariables` is now `Variables`, a report can also contain status variables and equipment constants
- `Init` is removed, add the variables, events, alarms and so on in `UseSecsGem<THandler>(feature => ...)`, or with `SecsGemServer.Feature.Edit(feature => ...)` before `StartAsync`. A mistake such as an id used twice throws there
- `SecsGemServer.Feature` is read-only, `Feature.StatusVariables[0].Value = 25` does not compile anymore. Use `Feature.Edit(f => f.StatusVariables[0].Value = 25)`, see [Reading and changing](#reading-and-changing)
- Objects you added to `Feature` are copied, changing them later does nothing. Values set in `ReadVariables` are only used for that message
- Messages do not wait for a slow method anymore, so different methods of the equipment can run at the same time, see `ISecsGemEquipment`
- `S5F1AlarmReportSend(id, false)` clears an alarm, see `Alarm.Active`. S5F5 reports if an alarm is set and not if it is enabled, `S5F5ListAlarmsRequest` sends S5F7 for that
- S7F1 only announces the upload and is optional, the process program exists after S7F3. S7F5 for an unknown one is answered with an empty list, `S7F5ProcessProgramRequest` returns null then
- In local control the host can also set up reports, events, alarms, traces and spooling, send terminal messages and set the clock. Commands, constants and process programs need remote control. Your own handlers can use `SecsGemFunctionType.Configuration` for that
- S6F5 is not answered anymore, only the equipment sends it
- Text is sent as UTF-8, set `SecsGemOption.TextEncoding` if the other side uses something else
- `Function.Select` and `Function.Deselect` are removed, select is automatic and secs4net does not support deselect
- `TcpBufferSize` is now the socket receive buffer and defaults to 65536, remove an explicit 4096 since it makes large messages very slow on Linux
- `OnEvent`, `ISecsGemServerEventHandler` and the event classes are replaced by `ISecsGemEquipment`, its methods return the answer for the host instead of setting `evt.Return`. Set it with `UseSecsGem<T>` or `SecsGemServer.Equipment`:

  | 1.x | 2.0 |
  | --- | --- |
  | `CommandExecute` | `ExecuteCommand`, returns a `HCACK` or a `CommandResult` that names the wrong parameters |
  | `GetStatusVariable`, `GetDataVariable` | `ReadVariables`, both in one call |
  | `SetEquipmentConstant` | `ApplyConstants`, can refuse now |
  | `TerminalDisplay` | `DisplayText` |
  | `SetTime` | `SetTime` |
  | `StateChange` | `ConnectionChanged` and `ControlChanged`, after the change and can not refuse it, use `GoOffline` to keep the host from going online |
  | `OrphanMessage` | `UnknownMessage` |
  | `Error` | `Error`, gets the `SecsGemException` |
  | `Message` | event `MessageReceived` |
  | `Init` | `UseSecsGem<T>(feature => ...)` |
  | `GetEquipmentConstant`, `DataChange`, `Stop` | removed, the library keeps the values and settings |

- The client works the same way with `ISecsGemHost` and `SecsGemClient.Host`: `AlarmReceived`, `EventReceived`, `TraceReceived`, `ExceptionReceived`, `ConnectionChanged`, `EquipmentOnlineChanged`. A state change can not be refused there either
- Commands, terminal messages and setting the clock are refused if the method is not implemented, they were accepted before
- If reading variables fails the host gets empty values instead of old ones
- `DataVariable.Description` is now `Name`, all variables have `Name` and `Unit`
- `TaskHelper`, `AsyncExecutionLock` and `SecsGemStreamHandlerCache` are not public anymore
- `State.Current` is split into `State.Connection` and `State.Control`, see [Connection and control state](#connection-and-control-state). `ControlEquipmentOffLine` is now `GemControlState.EquipmentOffline`, `ControlOffLine` is `HostOffline`. The client has `State.EquipmentOnline` instead of a control state
- `IsReadable` is now `IsOnline`, `IsOperable` is `CanOperate`, `WaitForState` is `WaitForConnection` and `WaitForControl`
- A lost connection does not take the equipment offline anymore, the host continues without S1F17. If it sends S1F17 anyway the answer is 2, already online. `InitialControlState` only applies to the start
- `State.TriggerAsync` is removed, use `GoOnlineRemote`, `GoOnlineLocal` and `GoOffline`
- Message handlers of the client are in `SecsGem.NetCore.Handler.Client`
- A constant without `Value` starts with its `Default`, report changes made on the equipment with `Function.SetEquipmentConstant`
- The variables and events GEM requires are added with ids from 900001, see [Standard variables and events](#standard-variables-and-events)
- `GoOnlineLocal` and `GoOnlineRemote` also work while offline, they ask the host with S1F1 first. `GoOffline` is new
- `S5F1AlarmReportSend` also sends the collection event of the alarm if the host enabled it
- A command or process program is refused if your method throws, before it was acknowledged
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

## Example

`SecsGem.NetCore.Example` is an etch tool and the host of the factory in one process: setting up reports, sending a recipe, running a lot, an alarm, the operator taking over, and a lost connection.

```bash
dotnet run --project SecsGem.NetCore.Example            # both, walks through the use cases
dotnet run --project SecsGem.NetCore.Example equipment  # only the tool on port 5000, connect your own host
```

- `EtchTool.cs`: the machine, knows nothing about SECS/GEM
- `EtchToolGem.cs`: connects the machine to the library, this is what you write for your equipment
- `FactoryHost.cs`: the host side
- `Program.cs`: the walkthrough

## SecsGemServer Usage

Works with every .NET host, such as an ASP.NET Core application, a worker service or `Host.CreateApplicationBuilder`.

    var builder = WebApplication.CreateBuilder(args);
    builder.Services.AddScoped<MyEquipment>();
    builder.Services.AddSecsGem(option =>
    {
        option.Target = new IPEndPoint(IPAddress.Any, 5000);
        // GEM requires to keep what the host configured, without a file it is lost on restart
        option.StoragePath = "secsgem.db";
    });
    var app = builder.Build();
    app.UseSecsGem<MyEquipment>(feature =>
    {
        feature.Device.Model = "Test Model";
        feature.Device.Revision = "Test Revision";
        feature.StatusVariables.Add(new StatusVariable { Id = 1, Name = "Test SV 1", Unit = "Test Unit 1" });
        feature.StatusVariables.Add(new StatusVariable { Id = 2, Name = "Test SV 2", Unit = "Test Unit 2" });
        feature.EquipmentConstants.Add(new EquipmentConstant { Id = 3, Name = "Test EC 1", Unit = "Test Unit 1", Min = 0, Max = 1000, Default = 0 });
        feature.DataVariables.Add(new DataVariable { Id = 4, Name = "Test DV 1", Unit = "Test Unit 1" });
        feature.Commands.Add(new Command { Name = "START", Description = "Start Production", });
        feature.Alarms.Add(new Alarm { Id = 1, Description = "Test Alarm", Enabled = false });
        feature.CollectionEvents.Add(new CollectionEvent { Id = 1, Name = "Test CE 1", Enabled = true });
        feature.Terminals.Add(new Terminal { Id = 1, Name = "Main Display" });
    });
    app.Run();

Without a host create it directly:

    var secsgem = new SecsGemServer(new SecsGemOption { Target = new(IPAddress.Any, 5000) });
    secsgem.Equipment = new MyEquipment(equipment);
    secsgem.Feature.Edit(feature =>
    {
        feature.StatusVariables.Add(new StatusVariable { Id = 1, Name = "Test SV 1", Unit = "Test Unit 1" });
    });
    await secsgem.StartAsync();

### Reading and changing

`Feature` can be read at any time from any thread, without a lock. What you got does not change anymore, read it again to see a later change. `Edit` is the only way to change something:

    var value = secsgem.Feature.StatusVariables[0].Value;

    secsgem.Feature.Edit(f =>
    {
        f.StatusVariables[0].Value = 25;
        f.ProcessPrograms.Add(new ProcessProgram { Id = "RECIPE1", Body = body });
    });

- Everyone sees all changes of an `Edit` at once when it returns. If it throws nothing is changed
- `f` is a copy that is only of use inside of the callback, objects you keep from it or added to it are not connected to `Feature`
- Only one `Edit` runs at a time, so do nothing slow inside. `async` does not compile, and calling `Edit` inside of `Edit` throws, that includes functions such as `SetEquipmentConstant`
- Every `Edit` copies the items, change many values in one `Edit` or provide them in `ReadVariables`
- Replace arrays such as `ProcessProgram.Body` instead of changing their elements

`ISecsGemEquipment` is what the equipment has to do or decide, the library does the rest. Every method is optional. With `UseSecsGem` it is a service and every call has its own scope.

    public class MyEquipment : ISecsGemEquipment
    {
        private readonly Machine _machine;

        public MyEquipment(Machine machine)
        {
            _machine = machine;
        }

        // S2F41, S2F49. After CommandReplyTimeout the host is told that it finishes later and this continues,
        // send an event such as S6F11EventReportSend once it is done
        public async Task<CommandResult> ExecuteCommand(CommandRequest request)
        {
            if (request.Command.Name != "START") return SECS_RESPONSE.HCACK.InvalidCommand;
            // Tells the host which parameter is wrong
            if (!request.Params.TryGetValue("LOT", out var lot)) return new CommandResult(SECS_RESPONSE.HCACK.ParameterError, ("LOT", SECS_RESPONSE.CPACK.InvalidValue));
            await _machine.Start(lot);
            return SECS_RESPONSE.HCACK.Ok;
        }

        // Status and data variables that are about to be sent, those not touched are sent with the value in Feature
        public async Task ReadVariables(IReadOnlyList<Variable> variables)
        {
            foreach (var x in variables) x.Value = await _machine.Read(x.Name);
        }

        // S2F15, and on start with the values kept from the last run. Feature has the old values until this returns Ok
        public async Task<SECS_RESPONSE.EAC> ApplyConstants(IReadOnlyList<EquipmentConstant> constants)
        {
            foreach (var x in constants) await _machine.Write(x.Name, x.Value);
            return SECS_RESPONSE.EAC.Ok;
        }

        // S10F3, S10F5, S10F9
        public async Task<SECS_RESPONSE.ACKC10> DisplayText(TerminalText text)
        {
            _machine.Show(text.Lines);
            return SECS_RESPONSE.ACKC10.Accepted;
        }

        // S2F31, false if it is not set
        public async Task<bool> SetTime(string time) => false;

        // S7F3, S7F17
        public async Task<SECS_RESPONSE.ACKC7> ChangeProcessProgram(ProcessProgram program, ProcessProgramChange change) => SECS_RESPONSE.ACKC7.Accept;

        // Already happened
        public async Task ConnectionChanged(GemConnectionState from, GemConnectionState to) { }
        public async Task ControlChanged(GemControlState from, GemControlState to) { }

        // Connection, bad messages, and exceptions of the methods above
        public async Task Error(SecsGemException error) => Console.WriteLine(error);
    }

Other messages are handled while a method runs, so a slow one does not block the host:

| Method | At the same time |
| --- | --- |
| `ExecuteCommand` | Up to 20 calls, so STOP arrives while START is running. More are refused with CannotDoNow |
| `ReadVariables`, `UnknownMessage`, `Error` | Several calls |
| `ApplyConstants`, `ChangeProcessProgram`, `DisplayText`, `SetTime` | One call each, in the order of the messages |
| `ConnectionChanged` | One call, messages wait until it returns |
| `ControlChanged` | Messages wait until it returns if the host caused the change. The operator can cause another one meanwhile |

A handler of your own (`SecsGemServer.Handler.Register`) does the same with `Context.ReplyLater(async () => { ...; await Context.ReplyAsync(item); })`.

### Connection and control state

They are independent, a lost connection does not change who controls the equipment:

| `State.Connection` | |
| --- | --- |
| `Disconnected`, `Connected`, `Selected` | Nothing to do, the library continues by itself |
| `Communicating` | S1F13 is accepted, ready to use |

| `State.Control` | |
| --- | --- |
| `EquipmentOffline` | The operator took it offline with `GoOffline`, the host can not bring it online |
| `HostOffline` | Waits for S1F17 of the host, or for the operator |
| `OnlineLocal` | The host can read and set up reports, events and so on |
| `OnlineRemote` | The host can also send commands, constants and process programs |

`State.IsOnline` and `State.CanOperate` tell if the host can do that right now, so they also need a connection. After the start the control state is `InitialControlState`, an online one is reached once the host answers S1F1. `GoOnlineLocal` and `GoOnlineRemote` without a connection do the same with the next one.

### If something fails

What the host gets if a method is not implemented or throws, a throwing one is also passed to `Error`:

| Method | Not implemented | Throws |
| --- | --- | --- |
| `ExecuteCommand` | CannotDoNow | CannotDoNow, or only `Error` if the host was already told that it finishes later |
| `ReadVariables` | The last `Value` | Empty values |
| `ApplyConstants` | Ok | Busy, the constants keep their old values. On start the start fails |
| `DisplayText` | WillNotBeDisplayed | WillNotBeDisplayed |
| `SetTime` | Refused | Refused |
| `ChangeProcessProgram` | Accept | PermissionNotGranted |
| `UnknownMessage` | S9F3 or S9F5 | S9F3 or S9F5 |

Functions you call, such as `S6F11EventReportSend`, throw a `SecsGemException` if they fail, connection problems are passed to `Error` too.

Every error is also logged. `AddSecsGem` uses the logging of the host, set the level of `SecsGem.NetCore` to `Debug` to see every message. Without a host set `SecsGemOption.Logger`, otherwise warnings and errors go to `Console.Error`.

### If the host is not there

Events (S6F11), alarms (S5F1) and exceptions (S5F9) can be sent at any time, no need to check the state first. They return if the host gets it:

| | |
| --- | --- |
| Online | Sent, true |
| Connection lost while online, the host turned on spooling | Kept until the host asks for it, true |
| Connection lost while online, no spooling | Dropped, false |
| The operator (`GoOffline`) or the host (S1F15) took it offline | Dropped, false. What was kept before stays |

An alarm is set or cleared in any case, so the host sees it with S5F5 later. An unknown id, or a host that is there but refuses or does not answer, is still an exception.

A host that just disconnects still wants the data. If it does not, it sends S1F15 first, or drops what was kept with S6F23.

### Standard variables and events

GEM requires some variables and collection events, the library adds them on start and keeps their values, the equipment is never asked for them. See `GemVariable` and `GemEvent` for the list. Their ids start at `SecsGemOption.StandardIdStart` (900000), e.g. `ControlState` is 900002. To use your own id define it yourself, set `StandardIdStart = null` to not have the others:

    feature.StatusVariables.Add(new StatusVariable { Id = 5, Name = "ControlState", Standard = GemVariable.ControlState });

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

With `SecsGemOption.StoragePath` reports, links, enabled events and alarms, equipment constants, spool settings, traces and spooled messages are kept in a SQLite file. They are restored on start and win over what the equipment set up, delete the file to start over. Only the parts that were changed are stored. Process programs are not stored, save them in `ProcessProgram` and add them to `ProcessPrograms` before the start.

### Spooling

If the host turned it on with S2F43, `S5F1`, `S5F9`, `S6F1` and `S6F11` are kept while the connection is lost, until the host asks for them with S6F23. `SpoolMax`, `SpoolMaxBytes` and `SpoolOverwrite` set the limit.

SecsGem.Function provides active methods that you can use to send event to host, see [If the host is not there](#if-the-host-is-not-there) for what they do without a connection.

All function's spec and naming are from [Hume software](http://www.hume.com/secs/)

    /// <summary>
    /// S1F13 Establish communication, sent automatically after the host connected
    /// </summary>
    /// <returns>If the host accepted it</returns>
    public async Task<bool> S1F13EstablishCommunicationRequest(CancellationToken ct = default);

    /// <summary>
    /// S5F1 Trigger alarm, message is only sent if the equipment is online and the alarm is enabled
    /// </summary>
    Task<bool> S5F1AlarmReportSend(SecsId id, CancellationToken ct = default);
    Task<bool> S5F1AlarmReportSend(SecsId id, bool active, CancellationToken ct = default);

    /// <summary>
    /// S10F1 Send single line terminal display
    /// </summary>
    /// <returns>Terminal display result</returns>
    public async Task<SECS_RESPONSE.ACKC10> S10F1TerminalRequest(byte id, string text, CancellationToken ct = default);

    /// <summary>
    /// S6F11 Send collection event, message is only sent if the event is enabled, ReadVariables is called for the variables of the linked reports
    /// </summary>
    public async Task<bool> S6F11EventReportSend(SecsId id, CancellationToken ct = default);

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
        // Format of the times that are sent, SecsTimeFormat.Long (16 characters) or Short (12) for older hosts
        TimeFormat = SecsTimeFormat.Extended,
        // Tcp receive buffer size, does not limit the message size
        TcpBufferSize = 65536,
        // Any ILogger, messages are logged at the Debug level. Warnings and errors go to Console.Error without one
        Logger = loggerFactory.CreateLogger("SecsGem"),
        // Message reply timeout
        T3 = 45000,
        // Control message (select, link test) reply timeout
        T6 = 5000,
        // Not selected timeout
        T7 = 10000,
    });

    // ISecsGemHost, every method is optional: AlarmReceived, EventReceived, TraceReceived, ExceptionReceived, DisplayText and so on
    client.Host = new MyHost();
    // Returns once communication is established, throws if that takes longer than T3
    await client.ConnectAsync();
    // The equipment refuses everything else while it is offline
    await client.Function.S1F17RequestOnline();

    var ecs = await client.Function.S2F29EquipmentConstantNamelistRequest();

`EventReceived` gets the values of the reports, S6F11 does not say which variables they are. The client fills in `Variable.Id` for reports it defined with `S2F33DefineReport`. If the equipment already had them call `S2F53RequestReportDefinitions` once.

## Message handler override

Messages the library does not know go to `UnknownMessage` in any control state. Return the reply, or null to answer that it is not known.

    public async Task<SecsMessage> UnknownMessage(SecsMessage message)
    {
        return message.S == 11 && message.F == 1 ? new SecsMessage(11, 2) { SecsItem = Item.B(1) } : null;
    }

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
