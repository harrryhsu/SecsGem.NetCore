using System.Text.Json;
using System.Text.Json.Serialization;

namespace SecsGem.NetCore
{
    internal sealed record StoredReport(SecsValue Id, List<SecsValue> Variables);

    internal sealed record StoredLink(SecsValue Id, List<SecsValue> Reports);

    internal sealed record StoredSwitch(SecsValue Id, bool Enabled);

    internal sealed record StoredConstant(SecsValue Id, SecsValue Value);

    /// <summary>
    /// Keeps what the host configured across restarts: reports, links, enabled events and alarms, constants and spooling. Traces are not kept, the host sets them up again.
    /// Each part is JSON, values and ids with the format they are sent in, see SecsValueJson in Message/SecsValue.cs.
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

        /// <summary>
        /// What is kept of Feature, the spool selection is kept by SaveSpool
        /// </summary>
        private readonly Dictionary<string, Func<SecsGemServerFeature, object>> _parts;

        private readonly Dictionary<string, string> _saved = new();

        public ServerSettings(SecsGemServer kernel, ISecsGemStorage storage)
        {
            _kernel = kernel;
            _storage = storage;

            _parts = new()
            {
                ["reports"] = f => f.CollectionReports.Select(x => new StoredReport(x.Id, x.Variables.Select(y => (SecsValue)y.Id).ToList())).ToList(),
                ["links"] = f => f.CollectionEvents.Select(x => new StoredLink(x.Id, x.CollectionReports.Select(y => (SecsValue)y).ToList())).ToList(),
                ["events"] = f => f.CollectionEvents.Select(x => new StoredSwitch(x.Id, x.Enabled)).ToList(),
                ["alarms"] = f => f.Alarms.Select(x => new StoredSwitch(x.Id, x.Enabled)).ToList(),
                ["constants"] = f => f.EquipmentConstants.Select(x => new StoredConstant(x.Id, x.Value)).ToList(),
            };
        }

        /// <summary>
        /// Write the parts of the next state that changed since the last save, called by Edit before the state is used.
        /// What the host never touched is not written, so a new version of the equipment can still change its own defaults.
        /// </summary>
        /// <exception cref="SecsGemException">Not stored, the parts already written are put back. Edit throws it, so nothing changed.</exception>
        public void Save(SecsGemServerFeature before, SecsGemServerFeature next)
        {
            lock (_saved)
            {
                // ponytail: serializes every part on every edit, compare per part first if a profile shows it
                var changed = _parts
                    .Select(x => (x.Key, Value: Serialize(x.Value(next))))
                    .Where(x => !_saved.TryGetValue(x.Key, out var old) || old != x.Value)
                    .ToList();
                var written = new List<string>();
                try
                {
                    foreach (var (key, value) in changed)
                    {
                        _storage.SetSetting(key, value);
                        written.Add(key);
                    }
                }
                catch (Exception ex)
                {
                    // An edit changes more than one part at times, such as a report with its links
                    foreach (var key in written)
                    {
                        try
                        {
                            _storage.SetSetting(key, _saved.GetValueOrDefault(key) ?? Serialize(_parts[key](before)));
                        }
                        catch { } // The storage failed already, the error below says so
                    }
                    throw new SecsGemException("Host settings not stored", ex);
                }
                foreach (var (key, value) in changed) _saved[key] = value;
            }
        }

        /// <summary>
        /// Write the spool selection, before it is used
        /// </summary>
        /// <exception cref="SecsGemException">Not stored</exception>
        public void SaveSpool(Dictionary<byte, byte[]> selection)
        {
            // List and not byte[], that would be base64
            var value = Serialize(selection.ToDictionary(x => x.Key, x => x.Value.ToList()));
            lock (_saved)
            {
                if (_saved.GetValueOrDefault("spool") == value) return;
                try
                {
                    _storage.SetSetting("spool", value);
                }
                catch (Exception ex)
                {
                    throw new SecsGemException("Spool selection not stored", ex);
                }
                _saved["spool"] = value;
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
                var loaded = new Dictionary<SecsId, List<SecsId>>(links);
                foreach (var x in items) loaded[x.Id.ToId()] = x.Reports.Select(y => y.ToId()).ToList();
                links = loaded;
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
                var loaded = new List<EquipmentConstant>();
                foreach (var x in items)
                {
                    var ec = f.EquipmentConstants.FirstOrDefault(y => y.Id == x.Id.ToId());
                    var value = x.Value;
                    if (ec == null || value.IsEmpty) continue;

                    // The type or the limits may be different in a new version of the equipment
                    if (!ec.IsValid(value, out value)) continue;
                    loaded.Add(((EquipmentConstant)ec).CopyWith(value));
                }
                constants.AddRange(loaded);
            });
            await Restore<Dictionary<byte, List<byte>>>("spool", items => _kernel.Spool.Selection = items.ToDictionary(x => x.Key, x => x.Value.ToArray()));

            foreach (var (key, part) in _parts) _saved[key] = Serialize(part(f.Current));
            _saved["spool"] = Serialize(_kernel.Spool.Selection.ToDictionary(x => x.Key, x => x.Value.ToList()));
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
