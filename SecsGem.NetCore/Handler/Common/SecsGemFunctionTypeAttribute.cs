namespace SecsGem.NetCore.Handler.Common
{
    /// <summary>
    /// Control state the equipment has to be in for a message, SxF0 is sent in the others
    /// </summary>
    public enum SecsGemFunctionType
    {
        /// <summary>
        /// Always allowed once connected
        /// </summary>
        Communication,

        /// <summary>
        /// Online local or remote, changes nothing
        /// </summary>
        ReadOnly,

        /// <summary>
        /// Online local or remote, changes what the host set up but nothing the operator at the equipment has to know about
        /// </summary>
        Configuration,

        /// <summary>
        /// Online remote only, can move something or change how the equipment processes
        /// </summary>
        Operation
    }

    [AttributeUsage(AttributeTargets.Class)]
    public class SecsGemFunctionTypeAttribute : Attribute
    {
        public SecsGemFunctionType Type { get; set; }

        public SecsGemFunctionTypeAttribute(SecsGemFunctionType type)
        {
            Type = type;
        }
    }
}