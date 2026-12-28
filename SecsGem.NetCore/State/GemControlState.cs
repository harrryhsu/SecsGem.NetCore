namespace SecsGem.NetCore.State
{
    /// <summary>
    /// Who controls the equipment, does not depend on the connection. The numbers are the ones of the GEM variable ControlState.
    /// </summary>
    public enum GemControlState
    {
        /// <summary>
        /// Taken offline by the operator, the host can not bring it online
        /// </summary>
        EquipmentOffline = 1,

        /// <summary>
        /// Offline until the host sends S1F17 or the operator goes online
        /// </summary>
        HostOffline = 3,

        /// <summary>
        /// Online, the operator is in control and the host can not send commands
        /// </summary>
        OnlineLocal = 4,

        /// <summary>
        /// Online, the host is in control
        /// </summary>
        OnlineRemote = 5
    }
}
