using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State.Server;

namespace SecsGem.NetCore
{
    /// <summary>
    /// What the equipment has to do or decide, the library does the rest. Implement what applies to the equipment,
    /// what is not implemented is refused.
    /// </summary>
    public interface ISecsGemEquipment : ISecsGemHandler
    {
        /// <summary>
        /// The host sent a command, S2F41 and S2F49. Return AsyncCompletion if it takes long and finish it in the background.
        /// </summary>
        Task<SECS_RESPONSE.HCACK> ExecuteCommand(CommandRequest request) => Task.FromResult(SECS_RESPONSE.HCACK.CannotDoNow);

        /// <summary>
        /// Set the Value of these status and data variables, they are about to be sent. Those not touched keep their value.
        /// If this throws all of them are sent empty.
        /// </summary>
        Task ReadVariables(IReadOnlyList<Variable> variables) => Task.CompletedTask;

        /// <summary>
        /// Use the new values of these constants, after S2F15 and on start with the values kept from the last run.
        /// Unless this returns Ok they get their old values back. The start fails if this throws.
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
        /// The host connected or disconnected, or the equipment went online or offline. It already happened,
        /// use GoOffline to keep the host from going online.
        /// </summary>
        Task StateChanged(GemServerStateModel from, GemServerStateModel to) => Task.CompletedTask;
    }
}
