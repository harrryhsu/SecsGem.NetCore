using Secs4Net;

namespace SecsGem.NetCore.Error
{
    /// <summary>
    /// The connection is up, but this message did not get the reply asked for
    /// </summary>
    public class SecsGemTransactionException : SecsGemException
    {
        /// <summary>
        /// The reply that was not expected, or for a timeout the message sent
        /// </summary>
        public SecsMessage SecsMessage { get; }

        public SecsGemTransactionException(SecsMessage message, string msg, Exception ex = null, SecsGemErrorCode code = SecsGemErrorCode.General) : base(msg, ex, code)
        {
            SecsMessage = message;
        }
    }
}
