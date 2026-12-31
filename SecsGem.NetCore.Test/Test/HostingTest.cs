using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SecsGem.NetCore.Test.Helper;

namespace SecsGem.NetCore.Test.Test
{
    public class HostingTest
    {
        [Test]
        public async Task Equipment_From_The_Host()
        {
            var builder = WebApplication.CreateBuilder();
            builder.Services.AddSingleton<HostedEquipment>();
            var logger = new TestLogger<SecsGemServer>();
            builder.Services.AddSingleton<ILogger<SecsGemServer>>(logger);
            builder.Services.AddSecsGem<HostedEquipment>(setup: feature => feature.Alarms.Add(new Alarm { Id = 1 }));
            await using var app = builder.Build();
            var server = app.Services.GetRequiredService<SecsGemServer>();
            Assert.That(server.Feature.Alarms, Has.Count.EqualTo(1));

            // Not possible without a connection, the caller is told and Error is not called
            await AssertEx.ThrowAsync<SecsGemConnectionException>(() => server.Function.Send(new SecsMessage(1, 1)));
            var equipment = app.Services.GetRequiredService<HostedEquipment>();
            Assert.That(equipment.Errors, Is.Empty);

            // The one registered instance is called, and the logger of the host is used
            await server.ReportAsync(new SecsGemException("first"));
            await server.ReportAsync(new SecsGemException("second"));
            Assert.That(equipment.Errors, Is.EqualTo(new[] { "first", "second" }));
            Assert.That(logger.Errors, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task Setup_Mistake_Stops_The_Start()
        {
            var builder = WebApplication.CreateBuilder();
            builder.Services.AddSingleton<HostedEquipment>();
            builder.Services.AddSecsGem<HostedEquipment>(setup: feature =>
            {
                feature.Alarms.Add(new Alarm { Id = 1 });
                feature.Alarms.Add(new Alarm { Id = 1 });
            });
            await using var app = builder.Build();
            // A mistake in the setup is not something to start with
            Assert.ThrowsAsync<ArgumentException>(() => app.StartAsync());
        }

        [Test]
        public async Task Equipment_Can_Inject_Server()
        {
            var builder = WebApplication.CreateBuilder();
            builder.Services.AddSingleton<EquipmentWithServer>();
            builder.Services.AddSecsGem<EquipmentWithServer>();
            await using var app = builder.Build();
            var server = app.Services.GetRequiredService<SecsGemServer>();
            var equipment = app.Services.GetRequiredService<EquipmentWithServer>();
            Assert.That(equipment.Server, Is.SameAs(server));

            await server.ReportAsync(new SecsGemException("hello"));
            Assert.That(equipment.Errors, Is.EqualTo(new[] { "hello" }));
        }

        public sealed class HostedEquipment : ISecsGemEquipment
        {
            public List<string> Errors { get; } = new();

            public async Task Error(SecsGemException error) => Errors.Add(error.Message);
        }

        public sealed class EquipmentWithServer(SecsGemServer server) : ISecsGemEquipment
        {
            public SecsGemServer Server => server;

            public List<string> Errors { get; } = new();

            public async Task Error(SecsGemException error) => Errors.Add(error.Message);
        }
    }
}
