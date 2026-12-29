namespace SecsGem.NetCore.Error
{
    /// <summary>
    /// What went wrong, so code can decide without reading the message
    /// </summary>
    public enum SecsGemErrorCode
    {
        /// <summary>
        /// Anything else, the message says what
        /// </summary>
        General,

        /// <summary>
        /// There is no connection to send it on
        /// </summary>
        NotConnected,

        /// <summary>
        /// The connection closed before the reply came
        /// </summary>
        Closed,

        /// <summary>
        /// Connected, but communication was not established within T3
        /// </summary>
        NotEstablished,

        /// <summary>
        /// The message could not be sent
        /// </summary>
        SendFailed,

        /// <summary>
        /// No reply within T3, the connection is still up
        /// </summary>
        ReplyTimeout,

        /// <summary>
        /// The other side answered SxF0, for example a command while the equipment is in local control
        /// </summary>
        Aborted,

        /// <summary>
        /// A reply that is not the one asked for, or not of the expected shape. Stream 9 is one.
        /// </summary>
        UnexpectedReply,

        /// <summary>
        /// The equipment has to be online for this
        /// </summary>
        NotOnline,
    }
}
