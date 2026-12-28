using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State.Server;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Function
{
    public class GemServerFunction
    {
        private readonly SecsGemServer _kernel;

        public GemServerFunction(SecsGemServer kernel)
        {
            _kernel = kernel;
        }

        /// <summary>
        /// S1F13 Establish communication to transition into control offline state
        /// </summary>
        /// <returns>If state transition succeeded</returns>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task<bool> S1F13EstablishCommunicationRequest(CancellationToken ct = default)
        {
            var reply = await _kernel.SendAsync(1, 13, L(
                A(_kernel.Feature.Device.Model),
                A(_kernel.Feature.Device.Revision)
            ), ct);

            var ack = reply.SecsItem[0].FirstValue<byte>();
            if (ack == 0)
            {
                if (_kernel.State.IsExact(GemServerStateModel.Selected))
                {
                    await _kernel.State.TriggerAsync(GemServerStateTrigger.EstablishCommunication, true);
                }
                return true;
            }
            else
            {
                await _kernel.Emit(new SecsGemErrorEvent
                {
                    Message = "Remote Rejected Communication Establishment Contextuest"
                });
                return false;
            }
        }

        /// <summary>
        /// S5F1 Set alarm, message is only sent if kernel state is readable and alarm is enabled
        /// </summary>
        /// <exception cref="SecsGemInvalidOperationException"></exception>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public Task S5F1AlarmReportSend(SecsId id, CancellationToken ct = default)
        {
            return S5F1AlarmReportSend(id, true, ct);
        }

        /// <summary>
        /// S5F1 Set or clear alarm, message is only sent if kernel state is readable and alarm is enabled
        /// </summary>
        /// <exception cref="SecsGemInvalidOperationException"></exception>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task S5F1AlarmReportSend(SecsId id, bool active, CancellationToken ct = default)
        {
            var alarm = _kernel.Feature.Alarms.FirstOrDefault(x => x.Id == id);
            if (alarm == null) throw new SecsGemException("Id not found");
            alarm.Active = active;
            if (!_kernel.State.IsReadable) throw new SecsGemInvalidOperationException();
            if (!alarm.Enabled) return;

            await _kernel.SendAsync(5, 1, L(
                B(alarm.Alcd),
                alarm.Id.ToItem(),
                A(alarm.Description)
            ), ct);
        }

        /// <summary>
        /// S10F1 Send single line terminal display
        /// </summary>
        /// <returns>Terminal display result</returns>
        /// <exception cref="SecsGemInvalidOperationException"></exception>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task<SECS_RESPONSE.ACKC10> S10F1TerminalRequest(byte id, string text, CancellationToken ct = default)
        {
            if (!_kernel.State.IsReadable) throw new SecsGemInvalidOperationException();

            var reply = await _kernel.SendAsync(10, 1, L(
                B(id),
                A(text)
            ), ct);

            var code = reply.SecsItem.FirstValue<byte>();
            return (SECS_RESPONSE.ACKC10)code;
        }

        /// <summary>
        /// S6F11 Send collection event, message is only sent if the event is enabled, the Get events of the variables in the linked reports are triggered to populate them
        /// </summary>
        /// <exception cref="SecsGemInvalidOperationException"></exception>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task S6F11EventReportSend(SecsId id, CancellationToken ct = default)
        {
            if (!_kernel.State.IsReadable) throw new SecsGemInvalidOperationException();

            var ce = _kernel.Feature.CollectionEvents.FirstOrDefault(x => x.Id == id);
            if (ce == null) throw new SecsGemException("Id not found");
            if (!ce.Enabled) return;

            await _kernel.SendAsync(6, 11, L(
                U4(0),
                ce.Id.ToItem(),
                await GetReports(ce)
            ), ct);
        }

        /// <summary>
        /// Refresh the variables of the linked reports and build the report list of S6F11 and S6F16
        /// </summary>
        internal async Task<Item> GetReports(CollectionEvent ce)
        {
            var variables = ce.CollectionReports.SelectMany(x => x.Variables).Distinct().ToList();
            var statusVariables = variables.OfType<StatusVariable>().ToList();
            var equipmentConstants = variables.OfType<EquipmentConstant>().ToList();

            await _kernel.Emit(new SecsGemGetDataVariableEvent { Params = variables.OfType<DataVariable>().ToList() });
            if (statusVariables.Count > 0) await _kernel.Emit(new SecsGemGetStatusVariableEvent { Params = statusVariables });
            if (equipmentConstants.Count > 0) await _kernel.Emit(new SecsGemGetEquipmentConstantEvent { Params = equipmentConstants });

            return L(ce.CollectionReports
                .Select(x => L(
                    x.Id.ToItem(),
                    L(x.Variables.Select(y => y.Value.ToItem()).ToArray())
                )).ToArray());
        }

        /// <summary>
        /// S5F9 Notify host of an equipment exception
        /// </summary>
        /// <exception cref="SecsGemInvalidOperationException"></exception>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task S5F9ExceptionPostNotify(string id, Exception ex, string recoveryMessage, DateTime timestamp = default, CancellationToken ct = default)
        {
            await S5F9ExceptionPostNotify(id, ex.GetType().Name, ex.Message, recoveryMessage, timestamp, ct);
        }

        /// <summary>
        /// S5F9 Notify host of an equipment exception
        /// </summary>
        /// <exception cref="SecsGemInvalidOperationException"></exception>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public async Task S5F9ExceptionPostNotify(string id, string type, string message, string recoveryMessage, DateTime timestamp = default, CancellationToken ct = default)
        {
            if (!_kernel.State.IsReadable) throw new SecsGemInvalidOperationException();
            if (timestamp == default) timestamp = DateTime.Now;

            await _kernel.SendAsync(5, 9, L(
                A(timestamp.ToSecsTime()),
                A(id),
                A(type),
                A(message),
                L(
                    recoveryMessage
                        .Chunk(40)
                        .Select(x => A(new string(x)))
                        .ToArray()
                )
            ), ct);
        }

        /// <summary>
        /// Send Separate.req and disconnect immediately, the server keeps listening for a new connection
        /// </summary>
        public Task Separate()
        {
            return _kernel.Disconnect();
        }

        /// <summary>
        /// Transition the local state machine to online remote
        /// </summary>
        /// <returns>If state transition succeeded</returns>
        public async Task<bool> GoOnlineRemote()
        {
            return await _kernel.State.TriggerAsync(GemServerStateTrigger.GoOnlineRemote, false);
        }

        /// <summary>
        /// Transition the local state machine to online local
        /// </summary>
        /// <returns>If state transition succeeded</returns>
        public async Task<bool> GoOnlineLocal()
        {
            return await _kernel.State.TriggerAsync(GemServerStateTrigger.GoOnlineLocal, false);
        }

        /// <summary>
        /// Send message to host
        /// </summary>
        /// <returns>Reply, or null if the message does not expect one</returns>
        /// <exception cref="SecsGemConnectionException"></exception>
        /// <exception cref="SecsGemTransactionException"></exception>
        public Task<SecsMessage> Send(SecsMessage message, CancellationToken ct = default)
        {
            return _kernel.SendAsync(message, ct);
        }
    }
}