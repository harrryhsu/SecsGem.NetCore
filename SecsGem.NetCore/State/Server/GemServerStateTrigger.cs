namespace SecsGem.NetCore.State.Server
{
    public enum GemServerStateTrigger
    {
        Connect,

        Disconnect,

        Select,

        EstablishCommunication,

        GoOffline,

        GoEquipmentOffline,

        GoOnlineLocal,

        GoOnlineRemote,
    }
}