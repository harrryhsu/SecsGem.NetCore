using SecsGem.NetCore.Standard;

namespace SecsGem.NetCore.Feature.Server
{
    /// <summary>
    /// Builds the variables and events GEM requires, with the ids you choose. Add the ones you want with Feature.Edit,
    /// fill the values of the status variables with Function.Read in ReadVariables.
    /// </summary>
    public static class GemStandards
    {
        /// <summary>
        /// One of the GemVariable members before AlarmId
        /// </summary>
        /// <exception cref="ArgumentException">It is a data variable</exception>
        public static StatusVariable StatusVariable(GemVariable standard, SecsId id) => standard < GemVariable.AlarmId
            ? new() { Id = id, Name = standard.ToString(), Unit = "", Standard = standard }
            : throw new ArgumentException($"{standard} is a data variable", nameof(standard));

        /// <summary>
        /// One of the GemVariable members from AlarmId on, they only have a value with their event
        /// </summary>
        /// <exception cref="ArgumentException">It is a status variable</exception>
        public static DataVariable DataVariable(GemVariable standard, SecsId id) => standard >= GemVariable.AlarmId
            ? new() { Id = id, Name = standard.ToString(), Unit = "", Standard = standard }
            : throw new ArgumentException($"{standard} is a status variable", nameof(standard));

        /// <param name="dataVariables">Ids of the data variables the library sends with it, see GemVariable</param>
        public static CollectionEvent Event(GemEvent standard, SecsId id, params SecsId[] dataVariables) =>
            new() { Id = id, Name = standard.ToString(), Standard = standard, DataVariables = dataVariables.ToList() };

        /// <summary>
        /// Add every variable and event GEM requires with the ids start plus their number, and link each event to the data variables the library sends with it.
        /// Ones already in the feature keep their id, so add your own first to choose theirs: Feature.Edit(f => GemStandards.AddAll(f, 900000)).
        /// </summary>
        public static void AddAll(SecsGemServerFeature feature, uint start)
        {
            foreach (var x in System.Enum.GetValues<GemVariable>())
            {
                if (!feature.IdOf(x).IsEmpty) continue;
                if (x < GemVariable.AlarmId) feature.StatusVariables.Add(StatusVariable(x, start + (uint)x));
                else feature.DataVariables.Add(DataVariable(x, start + (uint)x));
            }

            foreach (var x in System.Enum.GetValues<GemEvent>())
            {
                if (feature.IdOf(x).IsEmpty) feature.CollectionEvents.Add(Event(x, start + (uint)x));
                var ce = feature.CollectionEvents.First(y => y.Standard == x);
                foreach (var id in DataOf(x).Select(feature.IdOf).Where(id => !id.IsEmpty && !ce.DataVariables.Contains(id))) ce.DataVariables.Add(id);
            }
        }

        /// <summary>
        /// The data variables the library gives a value when it sends this event
        /// </summary>
        public static IReadOnlyList<GemVariable> DataOf(GemEvent standard) => standard switch
        {
            GemEvent.AlarmSet or GemEvent.AlarmClear => new[] { GemVariable.AlarmId },
            GemEvent.ConstantChange => new[] { GemVariable.ConstantId, GemVariable.ConstantValue },
            GemEvent.ProcessProgramChange => new[] { GemVariable.ProcessProgramName, GemVariable.ProcessProgramStatus },
            _ => Array.Empty<GemVariable>()
        };
    }
}
