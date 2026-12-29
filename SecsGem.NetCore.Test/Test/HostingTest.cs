using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SecsGem.NetCore.Test.Helper;

namespace SecsGem.NetCore.Test.Test
{
    public class HostingTest
    {
        /// <summary>
        /// Development validates scopes, resolving a scoped service outside of one throws
        /// </summary>
        [Test]
        public async Task Scoped_Equipment_In_Development()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
            builder.Services.AddScoped<ScopedEquipment>();
            var logger = new TestLogger<SecsGemServer>();
            builder.Services.AddSingleton<ILogger<SecsGemServer>>(logger);
            builder.Services.AddSecsGem<ScopedEquipment>(setup: feature => feature.Alarms.Add(new Alarm { Id = 1 }));
            await using var app = builder.Build();
            var server = app.Services.GetRequiredService<SecsGemServer>();
            Assert.That(server.Feature.Alarms, Has.Count.EqualTo(1));

            ScopedEquipment.Calls.Clear();
            // Not possible without a connection, the caller is told and Error is not called
            await AssertEx.ThrowAsync<SecsGemConnectionException>(() => server.Function.Send(new SecsMessage(1, 1)));
            Assert.That(ScopedEquipment.Calls, Is.Empty);

            // Each report gets its own scope
            await server.ReportAsync(new SecsGemException("first"));
            await server.ReportAsync(new SecsGemException("second"));
            Assert.That(ScopedEquipment.Calls, Is.EqualTo(new[] { "Error", "Dispose", "Error", "Dispose" }));
            // Also logged with the logger of the host
            Assert.That(logger.Errors, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task Setup_Mistake_Stops_The_Start()
        {
            var builder = WebApplication.CreateBuilder();
            builder.Services.AddScoped<ScopedEquipment>();
            builder.Services.AddSecsGem<ScopedEquipment>(setup: feature =>
            {
                feature.Alarms.Add(new Alarm { Id = 1 });
                feature.Alarms.Add(new Alarm { Id = 1 });
            });
            await using var app = builder.Build();
            // A mistake in the setup is not something to start with
            Assert.ThrowsAsync<ArgumentException>(() => app.StartAsync());
        }

        public sealed class ScopedEquipment : ISecsGemEquipment, IAsyncDisposable
        {
            public static List<string> Calls { get; } = new();

            public async Task Error(SecsGemException error) => Calls.Add("Error");

            public async ValueTask DisposeAsync() => Calls.Add("Dispose");
        }
    }
}
