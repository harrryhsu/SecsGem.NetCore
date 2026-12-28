using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Extension
{
    public static class SecsGemExtension
    {
        public static void AddSecsGem(this IServiceCollection collection, Action<SecsGemOption> configure = null)
        {
            var option = new SecsGemOption();
            configure?.Invoke(option);
            collection.AddSingleton<SecsGemServer>(p =>
            {
                option.Logger ??= p.GetService<ILogger<SecsGemServer>>();
                return new(option);
            });
            collection.AddHostedService(p => p.GetRequiredService<SecsGemServer>());
        }

        /// <typeparam name="TEquipment">Service that is called for everything the equipment has to do, every call has its own scope</typeparam>
        /// <param name="setup">Adds what the equipment has, runs right away and before the server starts</param>
        public static void UseSecsGem<TEquipment>(this IHost app, Action<SecsGemServerFeature> setup = null) where TEquipment : ISecsGemEquipment
        {
            var server = app.Services.GetRequiredService<SecsGemServer>();
            if (setup != null) server.Feature.Edit(setup);

            server.HandlerScope = async call =>
            {
                await using var scope = app.Services.CreateAsyncScope();
                await call(scope.ServiceProvider.GetRequiredService<TEquipment>());
            };
        }
    }
}
