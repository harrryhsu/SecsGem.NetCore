namespace SecsGem.NetCore.Feature.Common
{
    public class TerminalText
    {
        /// <summary>
        /// Terminal it is for, 0 if it is a broadcast
        /// </summary>
        public byte Id { get; init; }

        /// <summary>
        /// For every terminal
        /// </summary>
        public bool IsBroadcast { get; init; }

        public IReadOnlyList<string> Lines { get; init; }
    }
}
