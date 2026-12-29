using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Common;

namespace SecsGem.NetCore
{
    /// <summary>
    /// What both sides have in common, see ISecsGemEquipment and ISecsGemHost. Every method is optional.
    /// The other side gets the returned answer, or a refusal if the method throws.
    /// </summary>
    public interface ISecsGemHandler
    {
        /// <summary>
        /// Show a text to the operator, S10F3, S10F5 and S10F9 on the equipment, S10F1 on the host
        /// </summary>
        Task<SECS_RESPONSE.ACKC10> DisplayText(TerminalText text) => Task.FromResult(SECS_RESPONSE.ACKC10.WillNotBeDisplayed);

        /// <summary>
        /// A message the library does not know, in any control state. Return the reply, it is only sent if the other side asked for one,
        /// or null to answer that it is not known.
        /// </summary>
        Task<SecsMessage> UnknownMessage(SecsMessage message) => Task.FromResult<SecsMessage>(null);

        /// <summary>
        /// Something failed that no caller is told of: a message from the other side, something sent in the background, or another method of this handler.
        /// What a call of yours throws is not sent here. What is sent here is already logged, see SecsGemOption.Logger.
        /// The other side going away is not an error, ConnectionChanged tells that.
        /// It can be called while a message is handled, which then waits until this returns.
        /// </summary>
        Task Error(SecsGemException error) => Task.CompletedTask;
    }
}
