using Secs4Net;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Helper;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Storage
{
    /// <summary>
    /// Keeps what the host configured across restarts: reports, links, enabled events and alarms, constants, spooling and traces
    /// </summary>
    internal sealed class ServerSettings
    {
        private readonly SecsGemServer _kernel;

        private readonly SqliteStorage _storage;

        private readonly Dictionary<string, Func<Item>> _parts;

        private readonly Dictionary<string, byte[]> _saved = new();

        public ServerSettings(SecsGemServer kernel, SqliteStorage storage)
        {
            _kernel = kernel;
            _storage = storage;

            var f = kernel.Feature;
            _parts = new()
            {
                ["reports"] = () => List(f.CollectionReports, x => L(x.Id.ToItem(), List(x.Variables, y => y.Id.ToItem()))),
                ["links"] = () => List(f.CollectionEvents, x => L(x.Id.ToItem(), List(x.CollectionReports, y => y.Id.ToItem()))),
                ["events"] = () => List(f.CollectionEvents, x => L(x.Id.ToItem(), Boolean(x.Enabled))),
                ["alarms"] = () => List(f.Alarms, x => L(x.Id.ToItem(), Boolean(x.Enabled))),
                ["constants"] = () => List(f.EquipmentConstants, x => L(x.Id.ToItem(), x.Value.ToItem())),
                ["spool"] = () => kernel.Spool.ToItem(),
                ["traces"] = () => kernel.Traces.ToItem(),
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
                    var value = _parts[key]().Encode();
                    if (_saved.TryGetValue(key, out var old) && old.AsSpan().SequenceEqual(value)) continue;
                    _storage.Set(key, value);
                    _saved[key] = value;
                }
            }
        }

        /// <returns>Constants with a stored value</returns>
        public async Task<List<EquipmentConstant>> Restore()
        {
            var f = _kernel.Feature;
            var constants = new List<EquipmentConstant>();

            await Restore("reports", items =>
            {
                var reports = items.Select(x => (Id: x[0].ToId(), Variables: x[1].Items.Select(y => f.FindVariable(y.ToId())).ToList())).ToList();
                f.CollectionReports.Clear();
                foreach (var (id, variables) in reports)
                {
                    // The equipment does not have the variable anymore
                    if (!variables.Contains(null)) f.CollectionReports.Add(new CollectionReport { Id = id, Variables = variables });
                }
            });

            var links = f.CollectionEvents.ToDictionary(x => x.Id, x => x.CollectionReports.Select(y => y.Id).ToList());
            await Restore("links", items =>
            {
                foreach (var x in items) links[x[0].ToId()] = x[1].Items.Select(y => y.ToId()).ToList();
            });
            if (_storage.Get("reports") != null || _storage.Get("links") != null)
            {
                foreach (var ce in f.CollectionEvents)
                {
                    ce.CollectionReports = links[ce.Id].Select(x => f.CollectionReports.FirstOrDefault(y => y.Id == x)).Where(x => x != null).ToList();
                }
            }

            await Restore("events", items =>
            {
                foreach (var x in items)
                {
                    var ce = f.CollectionEvents.FirstOrDefault(y => y.Id == x[0].ToId());
                    if (ce != null) ce.Enabled = x[1].FirstValue<bool>();
                }
            });
            await Restore("alarms", items =>
            {
                foreach (var x in items)
                {
                    var alarm = f.Alarms.FirstOrDefault(y => y.Id == x[0].ToId());
                    if (alarm != null) alarm.Enabled = x[1].FirstValue<bool>();
                }
            });
            await Restore("constants", items =>
            {
                foreach (var x in items)
                {
                    var ec = f.EquipmentConstants.FirstOrDefault(y => y.Id == x[0].ToId());
                    var value = x[1].ToValue();
                    if (ec == null || value == null) continue;

                    // One element is read as itself, see ToValue
                    if (ec.Value is Array array && value.GetType() == array.GetType().GetElementType())
                    {
                        var wrapped = Array.CreateInstance(value.GetType(), 1);
                        wrapped.SetValue(value, 0);
                        value = wrapped;
                    }
                    // The type or the limits may be different in a new version of the equipment
                    if (!ec.TryConvert(value, out value)) continue;
                    ec.Value = value;
                    constants.Add(ec);
                }
            });
            await Restore("spool", _kernel.Spool.Select);
            await Restore("traces", items =>
            {
                foreach (var x in items) _kernel.Traces.Start(x);
            });

            foreach (var (key, part) in _parts) _saved[key] = part().Encode();
            return constants;
        }

        private async Task Restore(string key, Action<Item[]> apply)
        {
            var value = _storage.Get(key);
            if (value == null) return;

            try
            {
                apply(ItemHelper.Decode(value).Items);
            }
            catch (Exception ex)
            {
                // Better to run with the defaults than not at all
                await _kernel.Emit(new SecsGemErrorEvent { Message = $"Stored {key} can not be used", Exception = new SecsGemException("Stored settings can not be used", ex) });
            }
        }

        private static Item List<T>(IEnumerable<T> items, Func<T, Item> convert) => L(items.Select(convert).ToArray());
    }
}
