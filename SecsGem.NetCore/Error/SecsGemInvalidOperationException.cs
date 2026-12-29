namespace SecsGem.NetCore
{
    public class SecsGemInvalidOperationException : SecsGemException
    {
        public SecsGemInvalidOperationException(string msg = "The equipment is not online", Exception ex = null, SecsGemErrorCode code = SecsGemErrorCode.NotOnline) : base(msg, ex, code)
        {
        }
    }
}
