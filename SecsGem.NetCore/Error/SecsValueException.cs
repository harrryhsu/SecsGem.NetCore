namespace SecsGem.NetCore.Error
{
    /// <summary>
    /// A SecsValue is not of the shape read: not a list, no item at that index, or a value that does not fit.
    /// The library reads every message through SecsValue, so this is the one way a malformed message shows.
    /// </summary>
    public class SecsValueException : InvalidCastException
    {
        public SecsValueException(string msg, Exception ex = null) : base(msg, ex)
        {
        }
    }
}
