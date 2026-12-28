namespace SecsGem.NetCore.State.Server
{
    public enum GemServerStateTrigger
    {
        Connect,

        Disconnect,

        Select,

        EstablishCommunication,

        GoOnline,

        GoOffline,

        GoEquipmentOffline,

        GoOnlineLocal,

        GoOnlineRemote,
    }
}