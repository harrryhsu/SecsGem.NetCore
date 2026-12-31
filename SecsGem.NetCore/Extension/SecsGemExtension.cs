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
                // Resolved lazily so TEquipment can inject SecsGemServer without a DI cycle
                return new SecsGemServer(option, new LazyEquipment<TEquipment>(p), setup);
            });
            collection.AddHostedService(p => p.GetRequiredService<SecsGemServer>());
        }

        private sealed class LazyEquipment<TEquipment>(IServiceProvider services) : ISecsGemEquipment where TEquipment : ISecsGemEquipment
        {
            private readonly Lazy<TEquipment> _inner = new(() => services.GetRequiredService<TEquipment>());

            private ISecsGemEquipment Inner => _inner.Value;

            public Task<CommandResult> ExecuteCommand(CommandRequest request) => Inner.ExecuteCommand(request);
            public Task ReadVariables(IReadOnlyList<Variable> variables) => Inner.ReadVariables(variables);
            public Task<SecsAck.EAC> ValidateConstants(IReadOnlyList<EquipmentConstant> constants) => Inner.ValidateConstants(constants);
            public Task ApplyConstants(IReadOnlyList<EquipmentConstant> constants) => Inner.ApplyConstants(constants);
            public Task<bool> SetTime(string time) => Inner.SetTime(time);
            public Task<SecsAck.ACKC7> ChangeProcessProgram(ProcessProgram program, ProcessProgramChange change) => Inner.ChangeProcessProgram(program, change);
            public Task ConnectionChanged(GemConnectionState from, GemConnectionState to) => Inner.ConnectionChanged(from, to);
            public Task ControlChanged(GemControlState from, GemControlState to) => Inner.ControlChanged(from, to);
            public Task<SecsAck.ACKC10> DisplayText(TerminalText text) => Inner.DisplayText(text);
            public Task<SecsMessage> UnknownMessage(SecsMessage message) => Inner.UnknownMessage(message);
            public Task Error(SecsGemException error) => Inner.Error(error);
        }
    }
}
