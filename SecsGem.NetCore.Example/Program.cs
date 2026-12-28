using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using SecsGem.NetCore;
using SecsGem.NetCore.Example;
using SecsGem.NetCore.Extension;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State.Client;
using System.Net;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddSingleton<Equipment>();
builder.Services.AddSingleton<CustomSecsGemHandler>();
builder.Services.AddSecsGem(option =>
{
    option.Target = new IPEndPoint(IPAddress.Loopback, 5000);
    // Keeps what the host configured
    option.StoragePath = Path.Combine(AppContext.BaseDirectory, "secsgem.db");
});
builder.WebHost.ConfigureKestrel(serverOptions =>
{
    serverOptions.ListenAnyIP(8000);
});
var app = builder.Build();
app.UseSecsGem<CustomSecsGemHandler>(feature =>
{
    feature.Device.Model = "Test Model";
    feature.Device.Revision = "Test Revision";
    feature.StatusVariables.Add(new StatusVariable { Id = 1, Name = "Test SV 1", Unit = "Test Unit 1" });
    feature.EquipmentConstants.Add(new EquipmentConstant { Id = 2, Name = "ARG", Unit = "Test Unit 1", Min = 0, Max = 1000, Default = 0, Value = 0 });
    feature.DataVariables.Add(new DataVariable { Id = 3, Description = "Equipment running status", Unit = "boolean" });
    feature.Alarms.Add(new Alarm { Id = 1, Description = "Test Alarm", Enabled = false });
    feature.CollectionEvents.Add(new CollectionEvent { Id = 1, Name = "Test CE 1", Enabled = true });
    feature.Terminals.Add(new Terminal { Id = 1, Name = "Main Display", });
    feature.Commands.Add(new Command { Name = "START", Description = "Start Production", });
    feature.Commands.Add(new Command { Name = "STOP", Description = "Stop Production", });
});
await app.StartAsync();

var kernal = app.Services.GetService<SecsGemServer>();
var equipment = app.Services.GetService<Equipment>();

var client = new SecsGemClient(new SecsGemOption
{
    Target = new IPEndPoint(IPAddress.Loopback, 5000),
    ActiveConnect = true,
});
await client.ConnectAsync();
await client.State.WaitForState(GemClientStateModel.ControlOffLine);
await client.Function.S1F17RequestOnline();
await client.State.WaitForState(GemClientStateModel.ControlOnline);

await client.Function.S2F15NewEquipmentConstantSend(new List<EquipmentConstant>
{
    new() {
        Id = 2,
        Value = 20
    }
});
Console.WriteLine($"Equipment.Arg: {equipment.Arg}");
//Equipment.Arg: 20

await client.Function.S2F41HostCommandSend("START", new());
var sv = await client.Function.S1F3SelectedEquipmentStatusRequest(new SecsId[] { 1 });
Console.WriteLine($"Equipment.Running: {sv.FirstOrDefault().Value}");
//Equipment.Running: true

await client.Function.S2F41HostCommandSend("STOP", new());
sv = await client.Function.S1F3SelectedEquipmentStatusRequest(new SecsId[] { 1 });
Console.WriteLine($"Equipment.Running: {sv.FirstOrDefault().Value}");
//Equipment.Running: false

await client.Function.S10F3TerminalDisplaySingle(1, "Terminal Display");
Console.WriteLine($"Equipment.Terminal: {equipment.Display}");
//Equipment.Terminal: Terminal Display