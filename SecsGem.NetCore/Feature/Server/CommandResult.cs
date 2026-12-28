using SecsGem.NetCore.Enum;

namespace SecsGem.NetCore.Feature.Server
{
    /// <summary>
    /// Answer to a command. A plain HCACK is enough unless the host should know which parameter is wrong:
    /// new CommandResult(HCACK.ParameterError, ("LOT", CPACK.InvalidValue))
    /// </summary>
    public sealed class CommandResult
    {
        public SECS_RESPONSE.HCACK Code { get; }

        /// <summary>
        /// Parameters that are wrong
        /// </summary>
        public IReadOnlyList<(string Name, SECS_RESPONSE.CPACK Error)> Parameters { get; }

        public CommandResult(SECS_RESPONSE.HCACK code, params (string Name, SECS_RESPONSE.CPACK Error)[] parameters)
        {
            Code = code;
            Parameters = parameters;
        }

        public static implicit operator CommandResult(SECS_RESPONSE.HCACK code) => new(code);
    }
}
