using SecsGem.NetCore.Enum;

namespace SecsGem.NetCore.Feature.Server
{
    /// <summary>
    /// Status variable, data variable or equipment constant. They share one id space (VID) since a report refers to all of them.
    /// </summary>
    public class Variable : IVariable
    {
        public SecsId Id { get; init; }

        public string Name { get; set; }

        public string Unit { get; set; }

        /// <summary>
        /// Sent in the format of its type: string as A, bool as BOOLEAN, int as I4, uint as U4, double as F8, byte[] as B,
        /// object[] as a list and so on, a Secs4Net.Item is sent as it is, null is an empty list.
        /// S2F15 converts to the type of the current value of an equipment constant.
        /// </summary>
        public object Value { get; set; }

        /// <summary>
        /// Set to use an own id for a standard variable of GEM, the library adds the missing ones
        /// </summary>
        public GemVariable? Standard { get; init; }

        internal Variable Copy() => (Variable)MemberwiseClone();
    }
}
