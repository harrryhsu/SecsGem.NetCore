namespace SecsGem.NetCore.State
{
    /// <summary>
    /// How far the connection to the other side is
    /// </summary>
    public enum GemConnectionState
    {
        Disconnected,

        /// <summary>
        /// TCP is connected
        /// </summary>
        Connected,

        /// <summary>
        /// HSMS is selected, messages can be sent
        /// </summary>
        Selected,

        /// <summary>
        /// S1F13 is accepted, ready to use
        /// </summary>
        Communicating
    }
}
