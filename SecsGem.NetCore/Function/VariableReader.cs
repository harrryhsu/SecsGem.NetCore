using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Helper;
using SecsGem.NetCore.State.Server;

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

        /// <param name="values">Values of the standard data variables that belong to the event being sent</param>
        /// <returns>The values in the same order, empty if the equipment failed to read them</returns>
        public async Task<Item[]> Read(IEnumerable<Variable> variables, IReadOnlyDictionary<GemVariable, object> values = null)
        {
            var all = variables.ToList();
            var own = all.Where(IsOwn).Distinct().ToList();
            var ok = own.Count == 0 || await _kernel.NotifyAsync(x => x.ReadVariables(own));

            // No await from here on, another event may be sent at the same time and has its own values
            return all.Select(x =>
            {
                if (IsOwn(x)) return ok ? x.Value.ToItem() : Item.L();
                if (x.Standard is GemVariable standard)
                {
                    if (values != null && values.TryGetValue(standard, out var value)) x.Value = value;
                    else if (x is StatusVariable) value = x.Value = GetStandard(standard);
                    else value = x.Value;
                    return value.ToItem();
                }
                return x.Value.ToItem();
            }).ToArray();
        }

        private static bool IsOwn(Variable x) => x.Standard == null && x is (StatusVariable or DataVariable);

        private object GetStandard(GemVariable variable)
        {
            static Item Ids(IEnumerable<SecsId> ids) => Item.L(ids.Select(x => x.ToItem()).ToArray());

            var feature = _kernel.Feature;
            var spool = _kernel.Spool;
            return variable switch
            {
                GemVariable.Clock => DateTime.Now.ToSecsTime(),
                GemVariable.ControlState => _kernel.State.Current switch
                {
                    GemServerStateModel.ControlOnlineRemote => (byte)5,
                    GemServerStateModel.ControlOnlineLocal => (byte)4,
                    GemServerStateModel.ControlEquipmentOffLine => (byte)1,
                    _ => (byte)3
                },
                GemVariable.ProcessState => feature.ProcessState,
                GemVariable.PreviousProcessState => feature.PreviousProcessState,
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
