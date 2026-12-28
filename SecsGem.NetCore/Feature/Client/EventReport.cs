using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Feature.Client
{
    /// <summary>
    /// One S6F11 the equipment sent, a new one for every event
    /// </summary>
    public class EventReport
    {
        /// <summary>
        /// CEID
        /// </summary>
        public SecsId Id { get; init; }

        /// <summary>
        /// The linked reports with their values, the ids of the variables are known for the reports this client defined or asked for with S2F53
        /// </summary>
        public IReadOnlyList<CollectionReport> Reports { get; init; }
    }
}
