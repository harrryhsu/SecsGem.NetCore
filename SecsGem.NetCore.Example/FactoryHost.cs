using Microsoft.Extensions.Logging.Abstractions;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Client;
using SecsGem.NetCore.Feature.Server;
using System.Collections.Concurrent;
using System.Net;

namespace SecsGem.NetCore.Example
{
    /// <summary>
    /// The host of the factory, shows what the equipment reports
    /// </summary>
    public class FactoryHost : ISecsGemHost, IAsyncDisposable
    {
        private readonly ConcurrentDictionary<SecsId, TaskCompletionSource> _waiting = new();

        private Dictionary<SecsId, string> _events = new();

        private Dictionary<SecsId, string> _variables = new();

        public SecsGemClient Client { get; }

        public FactoryHost(IPEndPoint target)
        {
            Client = new SecsGemClient(new SecsGemOption
            {
                Target = target,
                // Error below shows them, a real host would use its own logger
                Logger = NullLogger.Instance
            });
            Client.Host = this;
        }

        /// <summary>
        /// Messages only have ids, ask for the names once
        /// </summary>
        public async Task LoadNames()
        {
            _events = (await Client.Function.S1F23CollectionEventNamelistRequest()).ToDictionary(x => x.Id, x => x.Name);
            _variables = (await Client.Function.S1F11StatusVariableNamelistRequest()).Cast<Variable>()
                .Concat(await Client.Function.S1F21DataVariableNamelistRequest())
                .Concat(await Client.Function.S2F29EquipmentConstantNamelistRequest())
                .ToDictionary(x => x.Id, x => x.Name);
        }

        /// <summary>
        /// Completes with the next event of this kind, call it before starting what causes it
        /// </summary>
        public Task Next(SecsId eventId)
        {
            var source = _waiting[eventId] = new(TaskCreationOptions.RunContinuationsAsynchronously);
            return source.Task.WaitAsync(TimeSpan.FromSeconds(30));
        }

        public async Task EventReceived(CollectionEvent collectionEvent)
        {
            var values = collectionEvent.CollectionReports.SelectMany(x => x.Variables).Select(x => $"{_variables.GetValueOrDefault(x.Id)}={x.Value}");
            Console.WriteLine($"  [host] Event {_events.GetValueOrDefault(collectionEvent.Id)} {string.Join(", ", values)}");
            if (_waiting.TryRemove(collectionEvent.Id, out var source)) source.SetResult();
        }

        public async Task AlarmReceived(Alarm alarm) => Console.WriteLine($"  [host] Alarm {(alarm.Active ? "set" : "cleared")}: {alarm.Description}");

        public async Task TraceReceived(TraceData trace) => Console.WriteLine($"  [host] Temperature trace: {string.Join(", ", trace.Values)}");

        public async Task Error(SecsGemException error) => Console.WriteLine($"  [host] Error: {error.Message}");

        public ValueTask DisposeAsync() => Client.DisposeAsync();
    }
}
