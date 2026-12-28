using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.Extension;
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
            app.UseSecsGem<ISecsGemServerEventHandler>();

            RecordingHandler.Calls.Clear();
            await app.Services.GetRequiredService<SecsGemServer>().StopAsync();
            Assert.That(RecordingHandler.Calls, Is.EqualTo(new[] { "Stop" }));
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
