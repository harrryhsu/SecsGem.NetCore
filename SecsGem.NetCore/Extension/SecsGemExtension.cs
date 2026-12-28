using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Extension
{
    public static class SecsGemExtension
    {
        public static void AddSecsGem(this IServiceCollection collection, Action<SecsGemOption> configure = null)
        {
            var option = new SecsGemOption();
            configure?.Invoke(option);
            collection.AddSingleton<SecsGemServer>(p => new(option));
            collection.AddHostedService(p => p.GetRequiredService<SecsGemServer>());
        }

        /// <param name="setup">Adds what the equipment has, runs right away and before the server starts</param>
        public static void UseSecsGem<THandler>(this WebApplication app, Action<SecsGemServerFeature> setup = null) where THandler : ISecsGemServerEventHandler
        {
            var kernel = app.Services.GetRequiredService<SecsGemServer>();
            setup?.Invoke(kernel.Feature);

            kernel.OnEvent += async (sender, e) =>
            {
                using var scope = app.Services.CreateScope();
                var handler = scope.ServiceProvider.GetRequiredService<THandler>() as ISecsGemServerEventHandler;
                var executer = new SecsGemServerEventExecuter(handler);
                await executer.Execute(e);
            };
        }
    }
}