![GitHub Actions Workflow Status](https://img.shields.io/github/actions/workflow/status/harrryhsu/SecsGem.NetCore/docker-image.yml)  [![NuGet Downloads](https://img.shields.io/nuget/dt/SecsGem.NetCore)](https://www.nuget.org/packages/SecsGem.NetCore)

# SecsGem.NetCore

SECS/GEM for .NET 10. Put your equipment on a factory host, or talk to equipment as the host.

You describe what the equipment has (variables, events, alarms, commands) and write the methods that touch the machine. The library does the rest: the connection, replies, control state, reports, spooling and traces. HSMS and SECS-II come from [secs4net](https://github.com/mkjeff/secs4net).

```bash
dotnet add package SecsGem.NetCore
```

2.0 is a new API. Coming from 1.x, expect to rewrite the code that uses this library.

## See it run

`SecsGem.NetCore.Example` is a simulated etch tool and a factory host in one process. It walks through going online, reports, recipes, running a lot, an alarm, the operator taking over and a lost connection.

```bash
dotnet run --project SecsGem.NetCore.Example            # the whole walkthrough
dotnet run --project SecsGem.NetCore.Example equipment  # only the tool on port 5000, for your own host
```

`EtchToolGem.cs` is the one to copy from: it connects a machine that knows nothing about SECS/GEM to this library.

## Equipment

```csharp
var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddSingleton<MyEquipment>();
builder.Services.AddSecsGem<MyEquipment>(option =>
{
    option.Target = new IPEndPoint(IPAddress.Any, 5000);
    option.Storage = new SqliteStorage("secsgem.db"); // keeps what the host set up
}, feature =>
{
    feature.Device.Model = "ETCH-1";
    feature.Device.Revision = "1.0";
    feature.StatusVariables.Add(new StatusVariable { Id = 1, Name = "Temperature", Unit = "C" });
    feature.DataVariables.Add(new DataVariable { Id = 2, Name = "LotId" });
    feature.EquipmentConstants.Add(new EquipmentConstant { Id = 3, Name = "MaxTemperature", Min = 50.0, Max = 120.0, Default = 90.0 });
    feature.CollectionEvents.Add(new CollectionEvent { Id = 1, Name = "LotCompleted", DataVariables = { 2 } }); // LotId has a value when it happens
    feature.Alarms.Add(new Alarm { Id = 1, Description = "Chamber too hot" });
    feature.Commands.Add(new Command { Name = "START" });
});
builder.Build().Run();
```

This works with any `IHost`, ASP.NET Core too. Without one, create a `SecsGemServer` with your equipment and the same setup, then call `StartAsync`.

`MyEquipment` is where the host reaches your machine:

```csharp
public class MyEquipment : ISecsGemEquipment
{
    // The host wants something done
    public async Task<CommandResult> ExecuteCommand(CommandRequest request)
    {
        if (request.Command.Name != "START") return SecsAck.HCACK.InvalidCommand;
        if (request.Params.GetValueOrDefault("LOT").ToText() is not { Length: > 0 } lot)
            return new CommandResult(SecsAck.HCACK.ParameterError, ("LOT", SecsAck.CPACK.InvalidValue));

        // Start lot here. AsyncCompletion: started, an event tells when it is done
        return SecsAck.HCACK.AsyncCompletion;
    }

    // These are about to be sent, fill in the current values
    public async Task ReadVariables(IReadOnlyList<Variable> variables)
    {
        foreach (var x in variables)
        {
            if (x.Name == "Temperature") x.Value = 60.5;
        }
    }

    // New settings, already checked against type, Min and Max. Say yes or no, change nothing yet.
    public async Task<SecsAck.EAC> ValidateConstants(IReadOnlyList<EquipmentConstant> constants) => SecsAck.EAC.Ok;

    // Accepted and stored, use them
    public async Task ApplyConstants(IReadOnlyList<EquipmentConstant> constants) { }

    // Something went wrong, it is also logged
    public async Task Error(SecsGemException error) { }
}
```

Every method is optional:

| Method | When | If you leave it out | If it throws |
| --- | --- | --- | --- |
| `ExecuteCommand` | S2F41, S2F49 | Refused | Refused |
| `ReadVariables` | Status variables are sent, one call for all of them in a message, standard ones too | The `Value` in `Feature` is sent, empty for standard ones | Empty values are sent |
| `ValidateConstants` | S2F15, and on start with the stored values. What it returns is the reply | Accepted | Busy, nothing changes. On start the start fails |
| `ApplyConstants` | After `ValidateConstants` said Ok and the values are stored | | Must not happen. Reported, the values stay. On start the start fails |
| `ChangeProcessProgram` | S7F3, S7F17 | Accepted | Refused |
| `DisplayText` | S10F3, S10F5, S10F9 | Refused | Refused |
| `SetTime` | S2F31 | Refused | Refused |
| `UnknownMessage` | A message the library does not know | S9F3 or S9F5 | S9F3 or S9F5 |
| `ConnectionChanged`, `ControlChanged` | It already changed. In line with the messages, return quickly | | |
| `Error` | Something failed that no call of yours is told of, see [Errors](#errors). In line with the messages, return quickly | | |

They can run at the same time, so STOP gets through while START is busy. Several commands and `ReadVariables` run at once. The constants methods, `ChangeProcessProgram`, `DisplayText` and `SetTime` get one call each at a time. What `ExecuteCommand` returns is the reply, and the host waits for it no longer than its T3. For long work start it, return `AsyncCompletion` and send an event when it is done. At most `MaxRunningHandlers` (64) messages are handled at once, also counting what an old connection left running. With more the host gets busy right away (`CannotDoNow`, `Busy`, SxF0 for the others), so a host that keeps sending can not stall the equipment. S1F1, S1F13, S1F15 and S1F17 do not count, the host can always check the equipment and go online or offline.

`ConnectionChanged`, `ControlChanged` and `Error` are different: they run in line with the messages, so the next message and the handling of the connection wait until they return. Hand anything slow to your own code.

### What you have to check

The library checks what it knows: the message is readable, the id or command exists, the control state allows it, and a constant fits its type, `Min` and `Max`. The rest is up to you:

- **Command parameters** arrive as the host sent them
- **Recipes** are just bytes. Refuse a bad one in `ChangeProcessProgram`, not in the middle of a lot. Watch out for `NaN`, `double.Parse` accepts it and every comparison with it is false
- **Constants** without `Min` and `Max` take every value of the right type. Check in `ValidateConstants` everything that can make `ApplyConstants` fail, such as limits between constants, a throw there is a bug
- **Safety** should never depend on what the host sends

### Telling the host

```csharp
// An event, with the data variable values that belong to it. They are not kept, so they only go out with this event
bool delivered = await gem.Function.S6F11EventReportSend(1, new Dictionary<SecsId, SecsValue> { [2] = "LOT-1" });

// An alarm, set and cleared
await gem.Function.S5F1AlarmReportSend(1, true);
await gem.Function.S5F1AlarmReportSend(1, false);

// Idle, running and so on, the numbers are yours
gem.Function.SetProcessState(2);

// The operator did something at the machine
gem.Function.SetEquipmentConstant(3, 80.0);
gem.Function.ProcessProgramChanged(new ProcessProgram { Id = "OXIDE", Body = body }, ProcessProgramChange.Edited);
await gem.Function.S10F1TerminalRequest(1, "Need help");
```

`gem` is the `SecsGemServer`, get it from the services.

You can send events and alarms at any time without checking the connection. The result tells if the host gets it:

| | |
| --- | --- |
| Online and enabled by the host | Sent, `true` |
| Connection lost while online, the host asked for spooling | Kept until the host picks it up, `true` |
| Connection lost, no spooling | Dropped, `false` |
| Someone took the equipment offline | Dropped, `false` |
| The host disabled it | Not sent, `false` |

For an alarm the result is about S5F1, not about the event that goes with it. The alarm itself is set or cleared either way. An unknown id, or a host that refuses or does not answer, throws a `SecsGemException`.

Events and alarms are off until the host enables them, or you set `Enabled = true`.

A status variable is read when the event is sent. If the value could have changed by then, use a data variable and give it with the event like `LotId` above.

### Feature

What the equipment has is fixed once the server is made, as GEM expects: add it all in the setup. Read `Feature` from any thread without a lock, what you read does not change later.

At runtime it changes through `Function`, which also tells the host, see [Telling the host](#telling-the-host): `S5F1AlarmReportSend` sets an alarm, `SetEquipmentConstant`, `SetProcessState` and `ProcessProgramChanged` change what the operator changed. The host changes the rest, such as reports and enabled events. A handler of your own changes it with `EditFeature`, see [Messages](#messages):

- Others see all changes of one `EditFeature` at once. If it throws, nothing changed
- Only one runs at a time, so nothing slow and no `EditFeature` inside of another
- What you add is copied, changing your own object afterwards does nothing

Ids are numbers or text. Use numbers, not every host takes text. Status variables, data variables and constants share one id space.

Values are `SecsValue`. Set one from a C# value and it is sent in that format: `250` is I4, `250u` is U4, `25.5` is F8, `"abc"` is text, `new[] { 1, 2 }` is an I4 array, `byte[]` is Binary. Use `SecsValue.L`, `SecsValue.U1` and `SecsValue.J` for the rest. `default` is an empty list, which GEM reads as unknown.

Read one with `ToInt32()`, `ToDouble()`, `ToArray<int>()` and so on. They take any format the value fits in exactly, so a U1 `5` reads as `5` with `ToInt32()`, and throw `SecsValueException`, an `InvalidCastException`, if it does not fit, like `1.5` with `ToInt32()`. `Items` and `value[i]` throw it too if the value is not a list or has no such item. `ToText()` never throws: it gives the text, numbers with spaces between them, or `null` for a list.

A constant from the host is converted to the format of the current value. A single value takes one element, an array takes any number.

### Who is in control

The connection and the control state are separate. A lost connection does not take the equipment offline.

| `State.Control` | |
| --- | --- |
| `EquipmentOffline` | The operator took it offline, the host can not change that |
| `HostOffline` | Waits for S1F17 from the host, or for the operator |
| `OnlineLocal` | The host can read, and set up reports, alarms, traces and so on |
| `OnlineRemote` | The host can also send commands, constants and recipes |

It starts with `InitialControlState`. The operator changes it with `GoOnlineRemote`, `GoOnlineLocal` and `GoOffline`, which also work without a connection.

`State.Connection` goes from `Disconnected` over `Connected` and `Selected` to `Communicating`. The library reconnects by itself. `State.IsOnline` and `State.CanOperate` combine both: what the host can do right now.

### If the connection is lost

If the host turned on spooling with S2F43, events, alarms, exceptions and trace data are kept while it is gone. It picks them up with S6F23, or drops them. This also happens if the host just disconnects while online. A host that does not want the data sends S1F15 first.

`SpoolMax`, `SpoolMaxBytes` and `SpoolOverwrite` limit how much is kept.

### What survives a restart

Everything the host set up is kept in `Storage`: reports, links, enabled events and alarms, constants, spooling and the spooled messages. Traces are not kept, the host sets them up again. What is stored wins over what you set up in `AddSecsGem`.

It is stored before anyone sees the change, so the host can rely on it once it has the reply. If storing fails, nothing changed: `SetEquipmentConstant` throws a `SecsGemException`, the host gets S9F7, for S2F15 Busy.

- `SqliteStorage(path)` keeps it in a file, delete the file to start over.
- `MemoryStorage` is the default, it is all gone when the process stops.
- Or implement `ISecsGemStorage` to keep it somewhere else. Calls come from several threads at once. `SetSetting` is called while other changes wait, so keep it quick.

Each part of the settings is JSON that you can read, with values and ids in the SECS format they are sent in. `SecsValue` is written like this by `System.Text.Json` too: `[{"id":{"format":"U4","value":2},"value":{"format":"F8","value":1.5}}]`. Spooled messages are kept as the SECS-II bytes they are sent as.

The server disposes the storage when it stops, so give each server its own.

Recipes are not stored. Save them in `ChangeProcessProgram` and add them to `ProcessPrograms` in the setup.

### Variables and events from GEM

GEM asks for a set of standard ones, such as `ControlState`, `Clock` or an event for every control state change, see `GemVariable` and `GemEvent`. The library does not add them, you choose which ones the equipment has and their ids. `GemStandards.AddAll` adds all of them with ids from a start number, ones you added before keep theirs:

```csharp
builder.Services.AddSecsGem<MyEquipment>(setup: f =>
{
    f.StatusVariables.Add(GemStandards.StatusVariable(GemVariable.ControlState, 5));
    GemStandards.AddAll(f, 900000);
});
```

Or add only some with `GemStandards.StatusVariable`, `DataVariable` and `Event`. The library sends a standard event when it happens, with its data variables, only if you added it. The values of the standard status variables come from `ReadVariables` like any other, `Function.ReadStandardVariableValue` gives what the library knows:

```csharp
foreach (var x in variables)
{
    if (x.Standard is GemVariable standard) x.Value = server.Function.ReadStandardVariableValue(standard);
}
```

## Host

```csharp
await using var client = new SecsGemClient(new SecsGemOption { Target = new IPEndPoint(IPAddress.Loopback, 5000) }, new MyHost());
await client.ConnectAsync();
await client.Function.S1F17RequestOnline();

// Report 1 has the lot and the temperature, send it with event 1
var report = new CollectionReport { Id = 1, Variables = new() { new() { Id = 2 }, new() { Id = 1 } } };
await client.Function.S2F33DefineReport(0, new[] { report });
await client.Function.S2F35LinkEventReport(0, new[] { new CollectionEvent { Id = 1, CollectionReports = new() { report.Id } } });
await client.Function.S2F37EnableDisableEventReport(true, new SecsId[] { 1 });

var result = await client.Function.S2F41HostCommandSend("START", new() { ["LOT"] = "LOT-1" });
Console.WriteLine($"{result.Code} {string.Join(", ", result.Parameters)}");
```

```csharp
public class MyHost : ISecsGemHost
{
    public async Task EventReceived(EventReport report)
    {
        foreach (var x in report.Reports.SelectMany(x => x.Variables)) Console.WriteLine($"{x.Id} = {x.Value}");
    }

    public async Task AlarmReceived(Alarm alarm) => Console.WriteLine($"{alarm.Description}: {alarm.Active}");
}
```

There is also `TraceReceived`, `ExceptionReceived`, `DisplayText`, `ConnectionChanged`, `EquipmentOnlineChanged`, `UnknownMessage` and `Error`, all optional.

- **The client does not reconnect by itself.** Call `ConnectAsync` again after `ConnectionChanged` to `Disconnected`, but do not await it inside of a method of `ISecsGemHost`, use `Task.Run`
- **Defining a report twice is refused**, and the equipment may still have yours from last time. Send S2F33 without reports first to delete them all
- **Events have no variable ids on the wire.** The client fills them in for reports it defined. If the equipment already had them, call `S2F53RequestReportDefinitions` once
- **A refused request throws** a `SecsGemTransactionException` with `Code` `Aborted`, for example a command while the equipment is in local control

## Errors

A call of yours that fails throws, and that is all: `Error` is not called for it. `Error` gets what nobody else is told of: a message from the other side that failed, an event, trace or spooled message sent in the background, a method of yours that threw. A lost connection is not an error, `ConnectionChanged` tells that.

| Exception | When |
| --- | --- |
| `SecsGemConnectionException` | No connection, or it closed or broke. Connect again |
| `SecsGemTransactionException` | The connection is up, but the message did not get the reply asked for. `SecsMessage` is that reply, for a timeout the message sent, null if the reply could not be read |
| `SecsGemInvalidOperationException` | The equipment has to be online for this |
| `SecsGemException` | Anything else, like an unknown id or host settings that could not be stored |

`Code` says what went wrong: `NotConnected`, `Closed`, `NotEstablished`, `SendFailed`, `ReplyTimeout`, `Aborted` (SxF0), `UnexpectedReply` (also stream 9, and a reply of the wrong shape), `NotOnline`, or `General` for anything else.

## Options

| Option | Default | |
| --- | --- | --- |
| `Target` | any, port 5000 | Where to listen or connect to |
| `DeviceId` | 0 | Has to be the same on both sides |
| `T3`, `T6`, `T7` | 45000, 5000, 10000 | Timeouts in ms: reply, control message, not selected |
| `TLinkTest` | 5000 | Link test interval in ms |
| `MaxRunningHandlers` | 64 | Messages handled at once, also counting what an old connection left running. Past it the other side gets the busy reply right away. S1F1, S1F13, S1F15 and S1F17 do not count |
| `Logger` | the one of the host | Any `ILogger`. Every message is logged at `Debug`. Without a logger, warnings and errors go to `Console.Error` |
| `TimeFormat` | `Extended` | `Long` (16 characters) or `Short` (12) for older hosts |
| `TextEncoding` | UTF-8 | Applies to the whole process |
| `TcpBufferSize` | 65536 | Small values make large messages slow |

Only for the equipment:

| Option | Default | |
| --- | --- | --- |
| `Storage` | `MemoryStorage` | Where the host settings and spooled messages are kept, see [What survives a restart](#what-survives-a-restart) |
| `InitialControlState` | `HostOffline` | Control state after the start |
| `SpoolMax`, `SpoolMaxBytes` | 10000, 100 MB | Limits for spooling, `SpoolMax = 0` turns it off |
| `SpoolOverwrite` | `false` | Drop the oldest message instead of the new one |
| `MaxReports`, `MaxVariablesPerReport` | 1000, 1000 | Limits for reports defined with S2F33 |
| `MaxProcessPrograms`, `MaxProcessProgramBytes` | 1000, 64 MB | Limits for process programs accepted with S7F3 |
| `MaxTraces`, `MaxTraceValuesPerMessage`, `MaxTraceBufferedBytes` | 100, 100000, 64 MB | Limits for traces started with S2F23 |

## Messages

| Stream | The equipment answers | The equipment sends |
| --- | --- | --- |
| 1 | F1, F3, F11, F13, F15, F17, F21, F23 | F1, F13 |
| 2 | F13, F15, F17, F23, F29, F31, F33, F35, F37, F41, F43, F49, F51, F53, F55, F57 | |
| 5 | F3, F5, F7 | F1, F9 |
| 6 | F15, F19, F23 | F1, F11 |
| 7 | F1, F3, F5, F17, F19 | |
| 9 | | F1, F3, F5, F7, F9, F13 |
| 10 | F3, F5, F9 | F1 |

The client has a method for each of them except S2F49, S6F15 and S6F19, use `Send` for those.

Not there: limits monitoring, S9F11, enhanced recipes, and recipe transfer started by the equipment.

For anything else, `Send` sends any message and `UnknownMessage` answers any message. A message is a `SecsMessage`, with its body as a `SecsValue`: `new SecsMessage(64, 1) { Body = SecsValue.L(1u, "x") }`. To add a message, or replace how a known one is handled, register a handler:

```csharp
[SecsGemStream(64, 1)]
[SecsGemFunctionType(SecsGemFunctionType.ReadOnly)] // allowed while online
public class S64F1 : SecsGemServerStreamHandler
{
    public override async Task Execute() => await Context.ReplyAsync(SecsValue.A($"Hello {Context.Message.Body?[0].ToText()}"));
}
```

```csharp
gem.Handler.Register<S64F1>();
```

By default a handler runs on the shared parallel channel, bounded by `SecsGemOption.MaxRunningHandlers`. To run related messages one at a time in arrival order, put them on the same `[SecsGemLane]`:

```csharp
[SecsGemStream(64, 1)]
[SecsGemFunctionType(SecsGemFunctionType.Operation)]
[SecsGemLane("Wafer")] // or SecsGemLane.ProcessPrograms, Constants, Terminal, Clock, Trace
public class S64F1 : SecsGemServerStreamHandler
{
    public override SecsValue? Busy => SecsValue.B(1); // sent if MaxRunningHandlers is reached, otherwise SxF0

    public override async Task Execute() => await Context.ReplyAsync(SecsValue.B(0));
}
```

Handlers with the same lane name wait for each other in arrival order; different lanes run in parallel, and every queued or running handler counts toward `MaxRunningHandlers`. Use a built-in name from `SecsGemLane` (`Constants`, `Terminal`, `Clock`, `ProcessPrograms`, `Trace`) if your custom handler should serialize with those built-in messages.

If reading the message throws, because it is not of the shape you expect, the other side gets S9F7 and `Error` is called, so there is no need to check the shape first. A handler changes the features with `EditFeature(f => ...)`, everything else changes them through `Function`, which also tells the host.

## Tests

```bash
pip install -r SecsGem.NetCore.Test/E2E/requirements.txt
dotnet test
```

The tests in `E2E` run both sides against [secsgem](https://github.com/bparzella/secsgem), an independent Python implementation. Without it they are skipped. Set `SECSGEM_PYTHON` to pick the interpreter, then a missing package is a failure. `docker build .` runs everything.
