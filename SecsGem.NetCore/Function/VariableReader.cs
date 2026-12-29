using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Function
{
    /// <summary>
    /// Values as they are sent to the host: status variables from the equipment, constants from the feature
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
        public async Task<SecsValue[]> Read(IReadOnlyList<IVariable> variables, IReadOnlyDictionary<SecsId, SecsValue> values = null)
        {
            values ??= new Dictionary<SecsId, SecsValue>();
            // Copies, so messages that are read at the same time do not mix. One call for all of them.
            var own = variables.Where(x => x is IStatusVariable && !values.ContainsKey(x.Id)).DistinctBy(x => x.Id).ToDictionary(x => x.Id, x => ((Variable)x).Copy());
            var ok = own.Count == 0 || await _kernel.NotifyAsync(x => x.ReadVariables(own.Values.ToList()));

            SecsValue GetValue(IVariable x)
            {
                if (values.TryGetValue(x.Id, out var value)) return value;
                // Only has a value with its event
                if (x is IDataVariable) return default;
                if (x is IStatusVariable) return ok ? own[x.Id].Value : default;
                return x.Value;
            }

            return variables.Select(GetValue).ToArray();
        }
    }
}
