using Secs4Net;

namespace SecsGem.NetCore.Error
{
    public class SecsGemTransactionException : SecsGemException
    {
        public override SecsGemExceptionType Type => SecsGemExceptionType.Transaction;

        public SecsMessage SecsMessage { get; set; }

        public SecsGemTransactionException(SecsMessage message, string msg) : base(msg)
        {
            SecsMessage = message;
        }

        public SecsGemTransactionException(SecsMessage message, string msg, Exception ex) : base(msg, ex)
        {
            SecsMessage = message;
        }
    }
}