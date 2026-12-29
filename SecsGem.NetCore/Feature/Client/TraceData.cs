namespace SecsGem.NetCore.Feature.Client
{
    public class TraceData
    {
        public SecsId Id { get; init; }

        /// <summary>
        /// Number of the last sample in Values
        /// </summary>
        public ulong Sample { get; init; }

        public string Time { get; init; }

        /// <summary>
        /// Values of the variables in the requested order, one sample after the other
        /// </summary>
        public IReadOnlyList<SecsValue> Values { get; init; }
    }
}
