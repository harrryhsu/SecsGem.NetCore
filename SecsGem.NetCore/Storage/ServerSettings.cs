using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Helper;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SecsGem.NetCore.Storage
{
    internal sealed record StoredReport(SecsValue Id, List<SecsValue> Variables);

    internal sealed record StoredLink(SecsValue Id, List<SecsValue> Reports);

    internal sealed record StoredSwitch(SecsValue Id, bool Enabled);

    internal sealed record StoredConstant(SecsValue Id, SecsValue Value);

    /// <summary>
    /// Keeps what the host configured across restarts: reports, links, enabled events and alarms, constants and spooling. Traces are not kept, the host sets them up again.
    /// Each part is JSON, values and ids with the format they are sent in, see SecsValueJson in SecsValue.cs.
    /// </summary>
    internal sealed class ServerSettings
    {
        private readonly SecsGemServer _kernel;

        private readonly ISecsGemStorage _storage;

        internal static readonly JsonSerializerOptions Json = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            // A constant may be NaN or infinity
            NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals,
            // The format by name only, a number could be anything
            Converters = { new JsonStringEnumConverter(null, allowIntegerValues: false) },
            // A value the host may set has to fit, or no save works anymore: two levels per list, plus the part around it
            MaxDepth = 2 * (ItemHelper.MaxDepth + 1) + 8,
        };

        private readonly Dictionary<string, Func<object>> _parts;

        private readonly Dictionary<string, string> _saved = new();

        public ServerSettings(SecsGemServer kernel, ISecsGemStorage storage)
        {
            _kernel = kernel;
            _storage = storage;

            var f = kernel.Feature;
            _parts = new()
            {
                ["reports"] = () => f.CollectionReports.Select(x => new StoredReport(x.Id, x.Variables.Select(y => (SecsValue)y.Id).ToList())).ToList(),
                ["links"] = () => f.CollectionEvents.Select(x => new StoredLink(x.Id, x.CollectionReports.Select(y => (SecsValue)y).ToList())).ToList(),
                ["events"] = () => f.CollectionEvents.Select(x => new StoredSwitch(x.Id, x.Enabled)).ToList(),
                ["alarms"] = () => f.Alarms.Select(x => new StoredSwitch(x.Id, x.Enabled)).ToList(),
                ["constants"] = () => f.EquipmentConstants.Select(x => new StoredConstant(x.Id, x.Value)).ToList(),
                // List and not byte[], that would be base64
                ["spool"] = () => kernel.Spool.Selection.ToDictionary(x => x.Key, x => x.Value.ToList()),
            };
        }

        /// <summary>
        /// Write the parts that changed since the last call. What the host never touched is not written,
        /// so a new version of the equipment can still change its own defaults.
        /// </summary>
        public void Save(params string[] keys)
        {
            lock (_saved)
            {
                foreach (var key in keys.Length == 0 ? _parts.Keys.ToArray() : keys)
                {
                    var value = Serialize(_parts[key]());
                    if (_saved.TryGetValue(key, out var old) && old == value) continue;
                    _storage.SetSetting(key, value);
                    _saved[key] = value;
                }
            }
        }

        /// <returns>Constants with their stored value, not used in Feature yet</returns>
        public async Task<List<EquipmentConstant>> Restore()
        {
            var f = _kernel.Feature;
            var constants = new List<EquipmentConstant>();

            await Restore<List<StoredReport>>("reports", items => f.Edit(e =>
            {
                e.CollectionReports.Clear();
                foreach (var x in items)
                {
                    var variables = x.Variables.Select(y => e.FindVariable(y.ToId())).ToList();
                    // The equipment may not have the variable anymore
                    if (!variables.Contains(null)) e.CollectionReports.Add(new CollectionReport { Id = x.Id.ToId(), Variables = variables });
                }
            }));

            var links = f.CollectionEvents.ToDictionary(x => x.Id, x => x.CollectionReports.ToList());
            await Restore<List<StoredLink>>("links", items =>
            {
                foreach (var x in items) links[x.Id.ToId()] = x.Reports.Select(y => y.ToId()).ToList();
            });
            if (_storage.GetSetting("reports") != null || _storage.GetSetting("links") != null)
            {
                f.Edit(e =>
                {
                    foreach (var ce in e.CollectionEvents)
                    {
                        ce.CollectionReports = links[ce.Id].Where(x => e.CollectionReports.Any(y => y.Id == x)).ToList();
                    }
                });
            }

            await Restore<List<StoredSwitch>>("events", items => f.Edit(e =>
            {
                foreach (var x in items)
                {
                    var ce = e.CollectionEvents.FirstOrDefault(y => y.Id == x.Id.ToId());
                    if (ce != null) ce.Enabled = x.Enabled;
                }
            }));
            await Restore<List<StoredSwitch>>("alarms", items => f.Edit(e =>
            {
                foreach (var x in items)
                {
                    var alarm = e.Alarms.FirstOrDefault(y => y.Id == x.Id.ToId());
                    if (alarm != null) alarm.Enabled = x.Enabled;
                }
            }));
            await Restore<List<StoredConstant>>("constants", items =>
            {
                foreach (var x in items)
                {
                    var ec = f.EquipmentConstants.FirstOrDefault(y => y.Id == x.Id.ToId());
                    var value = x.Value;
                    if (ec == null || value.IsEmpty) continue;

                    // The type or the limits may be different in a new version of the equipment
                    if (!ec.IsValid(value, out value)) continue;
                    constants.Add(((EquipmentConstant)ec).CopyWith(value));
                }
            });
            await Restore<Dictionary<byte, List<byte>>>("spool", items => _kernel.Spool.Selection = items.ToDictionary(x => x.Key, x => x.Value.ToArray()));

            foreach (var (key, part) in _parts) _saved[key] = Serialize(part());
            // Not in use yet, the next save has to write what the equipment decided
            if (constants.Count > 0) _saved.Remove("constants");
            return constants;
        }

        private async Task Restore<T>(string key, Action<T> apply)
        {
            var value = _storage.GetSetting(key);
            if (value == null) return;

            try
            {
                apply(JsonSerializer.Deserialize<T>(value, Json) ?? throw new JsonException("Stored null"));
            }
            catch (Exception ex)
            {
                // Better to run with the defaults than not at all
                await _kernel.ReportAsync(new SecsGemException($"Stored {key} can not be used", ex));
            }
        }

        private static string Serialize(object part) => JsonSerializer.Serialize(part, Json);
    }
}
