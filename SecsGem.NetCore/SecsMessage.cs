using SecsGem.NetCore.Error;

namespace SecsGem.NetCore
{
    /// <summary>
    /// A SECS-II message: stream, function, if a reply is expected, and the body
    /// </summary>
    public sealed class SecsMessage
    {
        public SecsMessage(byte s, byte f, bool replyExpected = true)
        {
            S = s;
            F = f;
            ReplyExpected = replyExpected;
        }

        public byte S { get; }

        public byte F { get; }

        public bool ReplyExpected { get; }

        /// <summary>
        /// Null if the message is only a header, like S1F1
        /// </summary>
        public SecsValue? Body { get; init; }

        /// <summary>
        /// The body to read, an empty list if there is none, so reading it throws a SecsValueException and nothing else
        /// </summary>
        internal SecsValue Root => Body ?? throw new SecsValueException($"{this} has no body");

        public override string ToString() => $"S{S}F{F}{(ReplyExpected ? " W" : "")}";
    }
}
