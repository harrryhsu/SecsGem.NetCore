using System.Diagnostics;

namespace SecsGem.NetCore.Handler
{
    [DebuggerDisplay("{FunctionType} S{Stream}F{Function}")]
    internal sealed class SecsGemStreamHandlerCache
    {
        public Type HandlerType { get; set; }

        public SecsGemFunctionType FunctionType { get; set; }

        public string Lane { get; set; }

        public int LaneMaxParallelism { get; set; } = 1;

        public int Stream { get; set; }

        public int Function { get; set; }

        public bool IsMatch(byte s, byte f)
        {
            return Stream == s && Function == f;
        }
    }
}
