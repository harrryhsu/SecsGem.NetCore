
namespace SecsGem.NetCore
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

        /// <summary>
        /// Blames the other side for a reply that does not read as it should. Only SecsValueException, a bug of the library is not their fault.
        /// </summary>
        internal static T Guard<T>(string from, Func<T> call)
        {
            try
            {
                return call();
            }
            catch (SecsValueException ex)
            {
                throw new SecsGemTransactionException(null, $"Unexpected reply from {from}: {ex.Message}", ex, SecsGemErrorCode.UnexpectedReply);
            }
        }

        /// <summary>
        /// Blames the other side for a reply that does not read as it should. Only SecsValueException, a bug of the library is not their fault.
        /// </summary>
        internal static async Task<T> Guard<T>(string from, Func<Task<T>> call)
        {
            try
            {
                return await call();
            }
            catch (SecsValueException ex)
            {
                throw new SecsGemTransactionException(null, $"Unexpected reply from {from}: {ex.Message}", ex, SecsGemErrorCode.UnexpectedReply);
            }
        }
    }
}
