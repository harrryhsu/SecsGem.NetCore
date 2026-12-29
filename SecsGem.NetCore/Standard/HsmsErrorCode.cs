namespace SecsGem.NetCore.Standard
{
    /// <summary>
    /// Function number of the stream 9 error messages
    /// </summary>
    public enum HsmsErrorCode
    {
        UnrecognizedDeviceId = 1,

        UnrecognizedStream = 3,

        UnrecognizedFunction = 5,

        IllegalData = 7,

        TransactionTimeout = 9,

        DataTooLong = 11,

        ConversationTimeout = 13,
    }
}
