using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SecsGem.NetCore;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Example;
using SecsGem.NetCore.Extension;
using SecsGem.NetCore.Feature.Common;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Storage;
using System.Net;
using System.Text;

var onlyEquipment = args.Contains("equipment");
var address = new IPEndPoint(onlyEquipment ? IPAddress.Any : IPAddress.Loopback, 5000);

// The equipment, this is all it takes besides EtchToolGem
var builder = Host.CreateApplicationBuilder(args);
builder.Logging.SetMinimumLevel(LogLevel.Warning);
// Debug shows every message
if (onlyEquipment) builder.Logging.AddFilter("SecsGem.NetCore", LogLevel.Debug);
builder.Services.AddSingleton<EtchTool>();
builder.Services.AddSingleton<EtchToolGem>();
builder.Services.AddSecsGem(option =>
{
    option.Target = address;
    // Keeps what the host set up, run the example twice and the constant is still there
    option.Storage = new SqliteStorage(Path.Combine(AppContext.BaseDirectory, "etch-tool.db"));
});
// After AddSecsGem, so it stops before the server
builder.Services.AddHostedService(x => x.GetRequiredService<EtchToolGem>());
using var app = builder.Build();
app.UseSecsGem<EtchToolGem>(EtchToolGem.Setup);

if (onlyEquipment)
{
    Console.WriteLine($"Waiting for a host on port {address.Port}, Ctrl+C to stop");
    await app.RunAsync();
    return;
}

await app.StartAsync();
var tool = app.Services.GetRequiredService<EtchTool>();
var equipment = app.Services.GetRequiredService<SecsGemServer>();

await using var host = new FactoryHost(address);
var gem = host.Client.Function;

Title("1. The host connects and brings the equipment online");
await host.Client.ConnectAsync();
Console.WriteLine($"Online: {await gem.S1F17RequestOnline()}, {host.Client.Device.Model} {host.Client.Device.Revision}");
await host.LoadNames();
var status = await gem.S1F3SelectedEquipmentStatusRequest(new SecsId[] { Ids.Temperature, Ids.Pressure, Ids.ControlState, Ids.Clock });
Console.WriteLine($"Temperature {status[Ids.Temperature]} C, pressure {status[Ids.Pressure]} mTorr, control state {status[Ids.ControlState]}, clock {status[Ids.Clock]}");

Title("2. The host chooses what it wants to be told");
// Start from scratch, the equipment kept the reports of the last time
await gem.S2F33DefineReport(0, Array.Empty<CollectionReport>());
var lotReport = Report("LOT", Ids.LotId, Ids.RecipeName);
var waferReport = Report("WAFER", Ids.LotId, Ids.WaferNumber, Ids.WaferTemperature);
var controlReport = Report("CONTROL", Ids.ControlState);
Console.WriteLine($"Define reports: {await gem.S2F33DefineReport(0, new[] { lotReport, waferReport, controlReport })}");
Console.WriteLine($"Link to events: {await gem.S2F35LinkEventReport(0, new[]
{
    Link(Ids.LotStarted, lotReport),
    Link(Ids.WaferDone, waferReport),
    Link(Ids.LotCompleted, lotReport),
    Link(Ids.LotAborted, lotReport),
    // Standard events, the library sends them when the control state changes
    Link(Ids.ControlLocal, controlReport),
    Link(Ids.ControlRemote, controlReport)
})}");
Console.WriteLine($"Enable events: {await gem.S2F37EnableDisableEventReport(true, new SecsId[] { Ids.LotStarted, Ids.WaferDone, Ids.LotCompleted, Ids.LotAborted, Ids.ControlLocal, Ids.ControlRemote })}");
Console.WriteLine($"Enable alarm: {await gem.S5F3EnableDisableAlarmSend(Ids.Overheat, true)}");
// Every event and alarm that happens while the connection is lost
Console.WriteLine($"Enable spooling: {(await gem.S2F43ResetSpooling(new() { [5] = Array.Empty<byte>(), [6] = Array.Empty<byte>() })).Accepted}");

Title("3. The host sends a recipe");
Console.WriteLine($"Broken recipe: {await gem.S7F3ProcessProgramSend("OXIDE", Encoding.UTF8.GetBytes("temperature=hot"))}");
Console.WriteLine($"Impossible recipe: {await gem.S7F3ProcessProgramSend("OXIDE", Encoding.UTF8.GetBytes("temperature=NaN;pressure=20"))}");
Console.WriteLine($"Good recipe: {await gem.S7F3ProcessProgramSend("OXIDE", Encoding.UTF8.GetBytes("temperature=60;pressure=20"))}");
Console.WriteLine($"Recipes on the tool: {string.Join(", ", await gem.S7F19CurrentProcessProgramDirRequest())}");

Title("4. The host changes a setting");
Console.WriteLine($"MaxTemperature 500: {await SetMaxTemperature(500)}");
Console.WriteLine($"MaxTemperature 80: {await SetMaxTemperature(80)}, the tool uses {tool.MaxTemperature}");

Title("5. The host runs a lot and records the temperature");
var wrong = await Start("LOT-1", "NITRIDE");
Console.WriteLine($"Unknown recipe: {wrong.Code}, {string.Join(", ", wrong.Parameters)}");
var completed = host.Next(Ids.LotCompleted);
Console.WriteLine($"START: {(await Start("LOT-1", "OXIDE")).Code}");
Console.WriteLine($"Trace: {await gem.S2F23TraceInitializeSend("T1", TimeSpan.FromMilliseconds(200), 6, 3, new SecsId[] { Ids.Temperature })}");
await completed;

Title("6. Something breaks, the tool pauses and recovers");
completed = host.Next(Ids.LotCompleted);
await Start("LOT-2", "OXIDE");
tool.BreakChiller();
await completed;

Title("7. The host aborts a lot");
var aborted = host.Next(Ids.LotAborted);
var firstWafer = host.Next(Ids.WaferDone);
await Start("LOT-3", "OXIDE");
await firstWafer;
Console.WriteLine($"STOP: {(await gem.S2F41HostCommandSend("STOP", new())).Code}");
await aborted;

Title("8. The operator takes over");
var local = host.Next(Ids.ControlLocal);
await equipment.Function.GoOnlineLocal();
await local;
Console.WriteLine($"Local, the host can still read: {(await gem.S1F3SelectedEquipmentStatusRequest(new SecsId[] { Ids.Temperature }))[Ids.Temperature]} C");
try
{
    await Start("LOT-4", "OXIDE");
}
catch (SecsGemTransactionException ex) when (ex.Code == SecsGemErrorCode.Aborted)
{
    Console.WriteLine("Local, but it can not start a lot");
}
Console.WriteLine($"Message to the operator: {await gem.S10F3TerminalDisplaySingle(1, "Please switch to remote")}");
var remote = host.Next(Ids.ControlRemote);
await equipment.Function.GoOnlineRemote();
await remote;
Console.WriteLine($"Equipment is {equipment.State.Control}");

Title("9. The connection is lost in the middle of a lot");
firstWafer = host.Next(Ids.WaferDone);
await Start("LOT-5", "OXIDE");
await firstWafer;
await gem.Separate();
Console.WriteLine("Disconnected, the tool continues");
while (tool.State != ToolState.Idle) await Task.Delay(100);
await host.Client.ConnectAsync();
Console.WriteLine($"Connected again, the equipment is still {equipment.State.Control}. Ask for what was missed:");
completed = host.Next(Ids.LotCompleted);
Console.WriteLine($"Spooled data: {await gem.S6F23RequestSpooledData()}");
await completed;

Title("Done");
await app.StopAsync();

static void Title(string text) => Console.WriteLine($"{Environment.NewLine}{text}");

static CollectionReport Report(SecsId id, params uint[] variables) => new() { Id = id, Variables = variables.Select(x => new Variable { Id = x }).ToList() };

static CollectionEvent Link(uint id, CollectionReport report) => new() { Id = id, CollectionReports = new() { report.Id } };

Task<CommandResult> Start(string lot, string recipe) => gem.S2F41HostCommandSend("START", new() { ["LOT"] = lot, ["RECIPE"] = recipe });

Task<SECS_RESPONSE.EAC> SetMaxTemperature(double value) => gem.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = Ids.MaxTemperature, Value = value } });
