using System.Diagnostics;

namespace SecsGem.NetCore.Handler.Common
{
    [DebuggerDisplay("{FunctionType} S{Stream}F{Function}")]
    internal sealed class SecsGemStreamHandlerCache
    {
        public Type HandlerType { get; set; }

        public SecsGemFunctionType FunctionType { get; set; }

        public SecsGemLane Lane { get; set; }

        public int Stream { get; set; }

        public int Function { get; set; }

        public bool IsMatch(byte s, byte f)
        {
            return Stream == s && Function == f;
        }
    }
}