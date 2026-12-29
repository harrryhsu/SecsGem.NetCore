namespace SecsGem.NetCore.Error
{
    /// <summary>
    /// The connection is missing, closed or broken
    /// </summary>
    public class SecsGemConnectionException : SecsGemException
    {
        public SecsGemConnectionException(string msg, Exception ex = null, SecsGemErrorCode code = SecsGemErrorCode.General) : base(msg, ex, code)
        {
        }
    }
}
