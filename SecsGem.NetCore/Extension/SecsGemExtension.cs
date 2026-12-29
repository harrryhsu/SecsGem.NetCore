using SecsGem.NetCore;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection
{
    public static class SecsGemExtension
    {
        /// <summary>
        /// Adds the server as a singleton and a hosted service
        /// </summary>
        /// <typeparam name="TEquipment">Your code, called for everything the equipment has to do. Register it yourself as a singleton, it is resolved once. For scoped services such as a DbContext, inject IServiceScopeFactory.</typeparam>
        /// <param name="setup">Adds what the equipment has, runs when the server is first resolved, which is before it starts. A mistake in it throws there.</param>
        public static void AddSecsGem<TEquipment>(this IServiceCollection collection, Action<SecsGemOption> configure = null, Action<SecsGemServerFeature> setup = null) where TEquipment : ISecsGemEquipment
        {
            var option = new SecsGemOption();
            configure?.Invoke(option);
            collection.AddSingleton<SecsGemServer>(p =>
            {
                option.Logger ??= p.GetService<ILogger<SecsGemServer>>();
                var server = new SecsGemServer(option, p.GetRequiredService<TEquipment>());
                if (setup != null) server.Feature.Edit(setup);
                return server;
            });
            collection.AddHostedService(p => p.GetRequiredService<SecsGemServer>());
        }
    }
}
