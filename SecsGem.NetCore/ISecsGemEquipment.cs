using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State;

namespace SecsGem.NetCore
{
    /// <summary>
    /// What the equipment has to do or decide, the library does the rest. Implement what applies to the equipment,
    /// what is not implemented is refused. Other messages are handled meanwhile, so different methods can run at the same time.
    /// ExecuteCommand, ReadVariables, UnknownMessage and Error can also run several times at once, the others only once.
    /// </summary>
    public interface ISecsGemEquipment : ISecsGemHandler
    {
        /// <summary>
        /// The host sent a command, S2F41 and S2F49. What you return is the reply: a HCACK, or a CommandResult to name the parameters that are wrong.
        /// The host waits for it no longer than its T3, so for long work start it, return AsyncCompletion and tell the host the end with an event.
        /// </summary>
        Task<CommandResult> ExecuteCommand(CommandRequest request) => Task.FromResult<CommandResult>(SECS_RESPONSE.HCACK.CannotDoNow);

        /// <summary>
        /// Set the Value of these status variables, they are about to be sent. One call for all of them in a message.
        /// They are copies for this one message, those not touched are sent with the value they have in Feature.
        /// Data variables are not read here, their values are given with S6F11EventReportSend.
        /// If this throws all of them are sent empty.
        /// </summary>
        Task ReadVariables(IReadOnlyList<Variable> variables) => Task.CompletedTask;

        /// <summary>
        /// Say if these new values can be used, S2F15 and on start with the values kept from the last run. Change nothing yet, ApplyConstants follows.
        /// What you return is the reply, check everything here that can make ApplyConstants fail. They are copies, Feature still has the old values.
        /// A throw is Busy, on start the start fails.
        /// </summary>
        Task<SECS_RESPONSE.EAC> ValidateConstants(IReadOnlyList<EquipmentConstant> constants) => Task.FromResult(SECS_RESPONSE.EAC.Ok);

        /// <summary>
        /// Use these values, ValidateConstants accepted them. Feature already has them and they are stored.
        /// Must not fail for values ValidateConstants accepted. If it throws anyway it is reported and the values stay, on start the start fails.
        /// </summary>
        Task ApplyConstants(IReadOnlyList<EquipmentConstant> constants) => Task.CompletedTask;

        /// <summary>
        /// Set the clock, S2F31
        /// </summary>
        /// <returns>If the clock is set</returns>
        Task<bool> SetTime(string time) => Task.FromResult(false);

        /// <summary>
        /// The host sent or deleted a process program, S7F3 and S7F17. The library changes Feature.ProcessPrograms if this returns Accept.
        /// </summary>
        Task<SECS_RESPONSE.ACKC7> ChangeProcessProgram(ProcessProgram program, ProcessProgramChange change) => Task.FromResult(SECS_RESPONSE.ACKC7.Accept);

        /// <summary>
        /// The host connected or disconnected, it already happened. Messages wait until this returns.
        /// </summary>
        Task ConnectionChanged(GemConnectionState from, GemConnectionState to) => Task.CompletedTask;

        /// <summary>
        /// The equipment went online or offline, or changed between local and remote. It already happened,
        /// use GoOffline to keep the host from going online. Messages wait until this returns if the host caused it.
        /// </summary>
        Task ControlChanged(GemControlState from, GemControlState to) => Task.CompletedTask;
    }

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
