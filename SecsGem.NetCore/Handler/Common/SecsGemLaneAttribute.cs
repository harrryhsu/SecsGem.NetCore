namespace SecsGem.NetCore.Handler
{
    /// <summary>
    /// Built-in lane names for handlers that run one after the other in message order
    /// </summary>
    public static class SecsGemLane
    {
        public const string Constants = "Constants";

        public const string Terminal = "Terminal";

        public const string Clock = "Clock";

        public const string ProcessPrograms = "ProcessPrograms";

        public const string Trace = "Trace";
    }

    /// <summary>
    /// Runs the handler on a named serial lane, one message at a time in order.
    /// Without it the handler runs on the shared parallel channel.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public class SecsGemLaneAttribute : Attribute
    {
        public string Lane { get; }

        public SecsGemLaneAttribute(string lane)
        {
            Lane = lane;
        }
    }
}
