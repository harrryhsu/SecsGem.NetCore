namespace SecsGem.NetCore.State.Server
{
    public enum GemServerStateModel
    {
        Disconnected = 0,

        Connected,

        Selected,

        /// <summary>
        /// Taken offline by the operator, the host can not bring it online
        /// </summary>
        ControlEquipmentOffLine,

        /// <summary>
        /// Offline until the host sends S1F17 or the operator goes online
        /// </summary>
        ControlOffLine,

        ControlOnlineLocal,

        ControlOnlineRemote,
    }
}