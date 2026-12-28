using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.State.Server;

namespace SecsGem.NetCore.Event.Server
{
    public delegate Task SecsGemEventHandler(SecsGemServer sender, SecsGemEvent e);

    /// <summary>
    /// What the equipment has to know or decide, implement only what applies to it. The rest is handled by the library,
    /// SecsGemServer.OnEvent also has the connection details, every message and the unhandled ones.
    /// </summary>
    public interface ISecsGemServerEventHandler
    {
        /// <summary>
        /// On SecsGem server start for initializing features and equipment data
        /// </summary>
        /// <param name="evt"></param>
        Task Init(SecsGemInitEvent evt) => Task.CompletedTask;

        /// <summary>
        /// On SecsGem server stop
        /// </summary>
        /// <param name="evt"></param>
        Task Stop(SecsGemStopEvent evt) => Task.CompletedTask;

        /// <summary>
        /// Request to populate Status Variables in evt.Params
        /// Triggered by S1F3, traces and reports that contain them
        /// </summary>
        /// <param name="evt"></param>
        Task GetStatusVariable(SecsGemGetStatusVariableEvent evt) => Task.CompletedTask;

        /// <summary>
        /// Request to populate Data Variables in evt.Params
        /// Triggered by reports that contain them
        /// </summary>
        /// <param name="evt"></param>
        Task GetDataVariable(SecsGemGetDataVariableEvent evt) => Task.CompletedTask;

        /// <summary>
        /// Request to populate Equipment Constants in evt.Params
        /// Triggered by S2F13 and reports that contain them
        /// </summary>
        /// <param name="evt"></param>
        Task GetEquipmentConstant(SecsGemGetEquipmentConstantEvent evt) => Task.CompletedTask;

        /// <summary>
        /// Apply the new values in evt.Params, Triggered by S2F15 and on start with the values kept from the last run
        /// </summary>
        /// <param name="evt"></param>
        Task SetEquipmentConstant(SecsGemSetEquipmentConstantEvent evt) => Task.CompletedTask;

        /// <summary>
        /// Command execute, Triggered by S2F41 and S2F49
        /// </summary>
        /// <param name="evt"></param>
        Task CommandExecute(SecsGemCommandExecuteEvent evt) => Task.CompletedTask;

        /// <summary>
        /// Request for displaying message on terminal
        /// Triggered by S10F3/S10F5/S10F9
        /// </summary>
        /// <param name="evt"></param>
        Task TerminalDisplay(SecsGemTerminalDisplayEvent evt) => Task.CompletedTask;

        /// <summary>
        /// Triggered when the host connects, disconnects, or the equipment goes online or offline,
        /// set evt.Accept to false will cancel the transition,
        /// if evt.Force is true, the evt.Accept has no effect, the message become notification only
        /// </summary>
        /// <param name="evt"></param>
        Task StateChange(SecsGemServerStateChangeEvent evt) => Task.CompletedTask;

        /// <summary>
        /// Error event for any SecsGem or HSMS exception
        /// </summary>
        /// <param name="evt"></param>
        Task Error(SecsGemErrorEvent evt) => Task.CompletedTask;

        /// <summary>
        /// Set time request, Triggered by S2F31
        /// </summary>
        /// <param name="evt"></param>
        Task SetTime(SecsGemSetTimeEvent evt) => Task.CompletedTask;

        /// <summary>
        /// The host sent or deleted a process program, Triggered by S7F3 and S7F17
        /// </summary>
        /// <param name="evt"></param>
        Task ProcessProgram(SecsGemProcessProgramEvent evt) => Task.CompletedTask;
    }

    public class SecsGemServerEventExecuter
    {
        private readonly ISecsGemServerEventHandler _handler;

        public SecsGemServerEventExecuter(ISecsGemServerEventHandler handler)
        {
            _handler = handler;
        }

        public async Task Execute(SecsGemEvent e)
        {
            switch (e.Event)
            {
                case SecsGemEventType.Init:
                    await _handler.Init(e as SecsGemInitEvent);
                    break;

                case SecsGemEventType.SetTime:
                    await _handler.SetTime(e as SecsGemSetTimeEvent);
                    break;

                case SecsGemEventType.Stop:
                    await _handler.Stop(e as SecsGemStopEvent);
                    break;

                case SecsGemEventType.GetStatusVariable:
                    await _handler.GetStatusVariable(e as SecsGemGetStatusVariableEvent);
                    break;

                case SecsGemEventType.GetDataVariable:
                    await _handler.GetDataVariable(e as SecsGemGetDataVariableEvent);
                    break;

                case SecsGemEventType.GetEquipmentConstant:
                    await _handler.GetEquipmentConstant(e as SecsGemGetEquipmentConstantEvent);
                    break;

                case SecsGemEventType.SetEquipmentConstant:
                    await _handler.SetEquipmentConstant(e as SecsGemSetEquipmentConstantEvent);
                    break;

                case SecsGemEventType.CommandExecute:
                    await _handler.CommandExecute(e as SecsGemCommandExecuteEvent);
                    break;

                case SecsGemEventType.TerminalDisplay:
                    await _handler.TerminalDisplay(e as SecsGemTerminalDisplayEvent);
                    break;

                // Below that is only the connection
                case SecsGemEventType.StateChange when e is SecsGemServerStateChangeEvent { Trigger: not (GemServerStateTrigger.Connect or GemServerStateTrigger.Select) }:
                    await _handler.StateChange(e as SecsGemServerStateChangeEvent);
                    break;

                case SecsGemEventType.ProcessProgram:
                    await _handler.ProcessProgram(e as SecsGemProcessProgramEvent);
                    break;

                case SecsGemEventType.Error:
                    await _handler.Error(e as SecsGemErrorEvent);
                    break;
            }
        }
    }
}