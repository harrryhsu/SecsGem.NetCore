namespace SecsGem.NetCore.Error
{
    public class SecsGemException : Exception
    {
        public SecsGemErrorCode Code { get; }

        public SecsGemException(string msg, Exception ex = null, SecsGemErrorCode code = SecsGemErrorCode.General) : base(msg, ex)
        {
            Code = code;
        }
    }
}
