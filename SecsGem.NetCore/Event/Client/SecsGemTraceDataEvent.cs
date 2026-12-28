using SecsGem.NetCore.Event.Common;

namespace SecsGem.NetCore.Event.Client
{
    public class SecsGemTraceDataEvent : SecsGemEvent
    {
        public override SecsGemEventType Event => SecsGemEventType.TraceData;

        public SecsId Id { get; set; }

        /// <summary>
        /// Number of the last sample in Values
        /// </summary>
        public ulong Sample { get; set; }

        public string Time { get; set; }

        /// <summary>
        /// Values of the variables in the requested order, one sample after the other
        /// </summary>
        public List<object> Values { get; set; }
    }
}
