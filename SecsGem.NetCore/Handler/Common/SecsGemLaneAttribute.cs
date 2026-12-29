namespace SecsGem.NetCore.Handler.Common
{
    /// <summary>
    /// Where the handler of a message runs
    /// </summary>
    public enum SecsGemLane
    {
        /// <summary>
        /// In line with the messages, the next one waits for it. Only for what is quick, it must not call the code of the user.
        /// </summary>
        Line,

        /// <summary>
        /// In the background, at the same time as others
        /// </summary>
        Parallel,

        /// <summary>
        /// In the background, one after the other in the order of the messages, for each of these
        /// </summary>
        Constants,

        Terminal,

        Clock,

        ProcessPrograms
    }

    /// <summary>
    /// Without it the handler runs in Line
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public class SecsGemLaneAttribute : Attribute
    {
        public SecsGemLane Lane { get; }

        public SecsGemLaneAttribute(SecsGemLane lane)
        {
            Lane = lane;
        }
    }
}
