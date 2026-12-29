using SecsGem.NetCore.Standard;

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
        /// Set it from a C# value, see SecsValue for the formats. The default is an empty list, unknown.
        /// S2F15 converts to the format of the current value of an equipment constant.
        /// </summary>
        public virtual SecsValue Value { get; set; }

        /// <summary>
        /// Which variable of GEM this is, see GemStandards. Without one for a GemVariable the library acts as if it did not exist.
        /// </summary>
        public GemVariable? Standard { get; init; }

        internal Variable Copy() => (Variable)MemberwiseClone();
    }
}
