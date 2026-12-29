using SecsGem.NetCore.Standard;

namespace SecsGem.NetCore.Feature.Client
{
    /// <summary>
    /// Answer to S2F43
    /// </summary>
    public sealed class SpoolingResult
    {
        public bool Accepted { get; init; }

        /// <summary>
        /// Streams that can not be spooled, may be empty if spooling is not possible at all
        /// </summary>
        public IReadOnlyList<(byte Stream, SECS_RESPONSE.STRACK Error, byte[] Functions)> Rejected { get; init; }
    }
}
