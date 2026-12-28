using SecsGem.NetCore.Feature.Client;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State;

namespace SecsGem.NetCore
{
    /// <summary>
    /// What the equipment reports to the host. Implement what is needed, the equipment gets its reply either way.
    /// Messages are handled one at a time, so the next one waits until the method returns.
    /// </summary>
    public interface ISecsGemHost : ISecsGemHandler
    {
        /// <summary>
        /// An alarm is set or cleared, S5F1
        /// </summary>
        Task AlarmReceived(Alarm alarm) => Task.CompletedTask;

        /// <summary>
        /// A collection event with its reports, S6F11. The message has no variable ids, they are set if the report was defined with
        /// S2F33DefineReport or read with S2F53RequestReportDefinitions of this client, otherwise Id.IsEmpty is true.
        /// </summary>
        Task EventReceived(CollectionEvent collectionEvent) => Task.CompletedTask;

        /// <summary>
        /// Samples of a trace, S6F1
        /// </summary>
        Task TraceReceived(TraceData trace) => Task.CompletedTask;

        /// <summary>
        /// Something went wrong on the equipment, S5F9
        /// </summary>
        Task ExceptionReceived(EquipmentException exception) => Task.CompletedTask;

        /// <summary>
        /// The state of the connection changed, it already happened
        /// </summary>
        Task ConnectionChanged(GemConnectionState from, GemConnectionState to) => Task.CompletedTask;

        /// <summary>
        /// The answer of the equipment shows that it is online or offline now, see SecsGemClient.State.EquipmentOnline
        /// </summary>
        Task EquipmentOnlineChanged(bool online) => Task.CompletedTask;
    }
}
