using SecsGem.NetCore.Feature;

namespace SecsGem.NetCore
{
    public class CommandRequest
    {
        public ICommand Command { get; init; }

        public IReadOnlyDictionary<string, SecsValue> Params { get; init; }

        /// <summary>
        /// Part of the equipment the command is for (OBJSPEC of S2F49), null for S2F41
        /// </summary>
        public string Target { get; init; }
    }
}
