namespace SecsGem.NetCore.Feature.Server
{
    public class CollectionEvent
    {
        public SecsId Id { get; init; }

        public string Name { get; set; }

        public bool Enabled { get; set; }

        public List<CollectionReport> CollectionReports { get; set; } = new();
    }
}