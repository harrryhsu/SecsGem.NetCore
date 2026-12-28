using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Helper;

namespace SecsGem.NetCore.Function
{
    /// <summary>
    /// Values as they are sent to the host: the standard ones from the library, the others from the equipment
    /// </summary>
    internal sealed class VariableReader
    {
        private readonly SecsGemServer _kernel;

        public VariableReader(SecsGemServer kernel)
        {
            _kernel = kernel;
        }

        /// <param name="values">Values that belong to the event being sent, by variable id</param>
        /// <returns>The values in the same order, empty if the equipment failed to read them</returns>
        public async Task<Item[]> Read(IReadOnlyList<IVariable> variables, IReadOnlyDictionary<SecsId, object> values = null)
        {
            values ??= new Dictionary<SecsId, object>();
            // Copies, so messages that are read at the same time do not mix. One call for all of them.
            var own = variables.Where(x => IsOwn(x) && !values.ContainsKey(x.Id)).DistinctBy(x => x.Id).ToDictionary(x => x.Id, x => ((Variable)x).Copy());
            var ok = own.Count == 0 || await _kernel.NotifyAsync(x => x.ReadVariables(own.Values.ToList()));

            object GetValue(IVariable x)
            {
                if (values.TryGetValue(x.Id, out var value)) return value;
                // Only has a value with its event
                if (x is IDataVariable) return null;
                if (IsOwn(x)) return ok ? own[x.Id].Value : null;
                return x.Standard is GemVariable standard ? GetStandard(standard) : x.Value;
            }

            return variables.Select(x => GetValue(x).ToItem()).ToArray();
        }

        private static bool IsOwn(IVariable x) => x.Standard == null && x is IStatusVariable;

        private object GetStandard(GemVariable variable)
        {
            static Item Ids(IEnumerable<SecsId> ids) => Item.L(ids.Select(x => x.ToItem()).ToArray());

            var feature = _kernel.Feature;
            var spool = _kernel.Spool;
            return variable switch
            {
                GemVariable.Clock => DateTime.Now.ToSecsTime(_kernel._option.TimeFormat),
                GemVariable.ControlState => (byte)_kernel.State.Control,
                GemVariable.ProcessState => feature.Device.ProcessState,
                GemVariable.PreviousProcessState => feature.Device.PreviousProcessState,
                GemVariable.EventsEnabled => Ids(feature.CollectionEvents.Where(x => x.Enabled).Select(x => x.Id)),
                GemVariable.AlarmsEnabled => Ids(feature.Alarms.Where(x => x.Enabled).Select(x => x.Id)),
                GemVariable.AlarmsSet => Ids(feature.Alarms.Where(x => x.Active).Select(x => x.Id)),
                GemVariable.Model => feature.Device.Model ?? "",
                GemVariable.SoftwareRevision => feature.Device.Revision ?? "",
                GemVariable.SpoolState => (byte)(spool.Active ? 2 : 1),
                GemVariable.SpoolCountActual => spool.Count,
                GemVariable.SpoolCountTotal => spool.Total,
                GemVariable.SpoolStartTime => spool.StartTime,
                GemVariable.SpoolFullTime => spool.FullTime,
                _ => null
            };
        }
    }
}
