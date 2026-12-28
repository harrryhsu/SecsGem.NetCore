using SecsGem.NetCore.Enum;

namespace SecsGem.NetCore.Feature.Server
{
    public class CollectionEvent : ICollectionEvent
    {
        public SecsId Id { get; init; }

        public string Name { get; set; }

        public bool Enabled { get; set; }

        public List<CollectionReport> CollectionReports { get; set; } = new();

        /// <summary>
        /// Set to use an own id for a standard event of GEM, the library adds the missing ones
        /// </summary>
        public GemEvent? Standard { get; init; }

        IReadOnlyList<ICollectionReport> ICollectionEvent.CollectionReports => CollectionReports;

        internal CollectionEvent Copy(Func<CollectionReport, CollectionReport> getReport)
        {
            var copy = (CollectionEvent)MemberwiseClone();
            copy.CollectionReports = CollectionReports.Select(getReport).ToList();
            return copy;
        }
    }
}
