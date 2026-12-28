using SecsGem.NetCore.Enum;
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
        /// The host sent a command, S2F41 and S2F49. If this takes longer than SecsGemOption.CommandReplyTimeout the host is told
        /// that it finishes later (AsyncCompletion) and this continues. After that the host only learns the result from an event or alarm
        /// you send, and a refusal or exception goes to Error. Return a HCACK, or a CommandResult to name the parameters that are wrong.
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
        /// Use the new values of these constants, after S2F15 and on start with the values kept from the last run.
        /// They are copies, Feature keeps the old values until this returns Ok. The start fails if this throws.
        /// </summary>
        Task<SECS_RESPONSE.EAC> ApplyConstants(IReadOnlyList<EquipmentConstant> constants) => Task.FromResult(SECS_RESPONSE.EAC.Ok);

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
}
