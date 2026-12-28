using SecsGem.NetCore.Enum;

namespace SecsGem.NetCore.Feature.Server
{
    public class CollectionEvent : ICollectionEvent
    {
        public SecsId Id { get; init; }

        public string Name { get; set; }

        public bool Enabled { get; set; }

        /// <summary>
        /// Ids of the reports linked to this event with S2F35, they are in CollectionReports of the feature
        /// </summary>
        public List<SecsId> CollectionReports { get; set; } = new();

        /// <summary>
        /// Data variables that have a value when this event happens. The host asks for them with S1F23 to know what it can put in the reports of this event,
        /// status variables are always valid and are not listed.
        /// </summary>
        public List<SecsId> DataVariables { get; set; } = new();

        /// <summary>
        /// Set to use an own id for a standard event of GEM, the library adds the missing ones
        /// </summary>
        public GemEvent? Standard { get; init; }

        IReadOnlyList<SecsId> ICollectionEvent.CollectionReports => CollectionReports;

        IReadOnlyList<SecsId> ICollectionEvent.DataVariables => DataVariables;

        internal CollectionEvent Copy()
        {
            var copy = (CollectionEvent)MemberwiseClone();
            copy.CollectionReports = CollectionReports.ToList();
            copy.DataVariables = DataVariables.ToList();
            return copy;
        }
    }
}
