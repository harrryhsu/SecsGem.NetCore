
namespace SecsGem.NetCore
{
    /// <summary>
    /// Answer to a command. A plain HCACK is enough unless the host should know which parameter is wrong:
    /// new CommandResult(HCACK.ParameterError, ("LOT", CPACK.InvalidValue))
    /// </summary>
    public sealed class CommandResult
    {
        public SecsAck.HCACK Code { get; }

        /// <summary>
        /// Parameters that are wrong
        /// </summary>
        public IReadOnlyList<(string Name, SecsAck.CPACK Error)> Parameters { get; }

        public CommandResult(SecsAck.HCACK code, params (string Name, SecsAck.CPACK Error)[] parameters)
        {
            Code = code;
            Parameters = parameters;
        }

        public static implicit operator CommandResult(SecsAck.HCACK code) => new(code);
    }
}
