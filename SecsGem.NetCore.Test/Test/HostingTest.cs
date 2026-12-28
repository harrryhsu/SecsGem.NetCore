using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.Extension;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State.Server;
using System.Reflection;

namespace SecsGem.NetCore.Test.Test
{
    public class HostingTest
    {
        /// <summary>
        /// Development validates scopes, resolving a scoped handler outside of one throws
        /// </summary>
        [Test]
        public async Task Scoped_Handler_In_Development()
        {
            var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
            builder.Services.AddScoped(_ => DispatchProxy.Create<ISecsGemServerEventHandler, RecordingHandler>());
            builder.Services.AddSecsGem();
            await using var app = builder.Build();
            app.UseSecsGem<ISecsGemServerEventHandler>(feature => feature.Alarms.Add(new Alarm { Id = 1 }));
            var server = app.Services.GetRequiredService<SecsGemServer>();
            Assert.That(server.Feature.Alarms, Has.Count.EqualTo(1));

            RecordingHandler.Calls.Clear();
            await server.State.TriggerAsync(GemServerStateTrigger.GoOnline); // Not possible without a connection
            Assert.That(RecordingHandler.Calls, Is.EqualTo(new[] { "Error" }));

            // A mistake in the setup is not something to start with
            Assert.Throws<ArgumentException>(() => app.UseSecsGem<ISecsGemServerEventHandler>(feature => feature.Alarms.Add(new Alarm { Id = 1 })));
        }

        public class RecordingHandler : DispatchProxy
        {
            public static List<string> Calls { get; } = new();

            protected override object Invoke(MethodInfo method, object[] args)
            {
                Calls.Add(method.Name);
                return Task.CompletedTask;
            }
        }
    }
}
