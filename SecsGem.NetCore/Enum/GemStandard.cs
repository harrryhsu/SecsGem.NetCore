namespace SecsGem.NetCore.Enum
{
    /// <summary>
    /// Variables GEM requires, the library keeps their values. Ids are SecsGemOption.StandardIdStart plus the number,
    /// define a variable with Standard set to use another id.
    /// </summary>
    public enum GemVariable
    {
        Clock = 1,

        /// <summary>
        /// 1 equipment offline, 2 attempt online, 3 host offline, 4 online local, 5 online remote
        /// </summary>
        ControlState,

        ProcessState,

        PreviousProcessState,

        EventsEnabled,

        AlarmsEnabled,

        AlarmsSet,

        Model,

        SoftwareRevision,

        /// <summary>
        /// 1 inactive, 2 active
        /// </summary>
        SpoolState,

        SpoolCountActual,

        SpoolCountTotal,

        SpoolStartTime,

        SpoolFullTime,

        /// <summary>
        /// Data variable, id of the alarm that was set or cleared
        /// </summary>
        AlarmId = 101,

        /// <summary>
        /// Data variable, id of the equipment constant the operator changed
        /// </summary>
        ConstantId,

        /// <summary>
        /// Data variable, new value of the equipment constant the operator changed
        /// </summary>
        ConstantValue,

        /// <summary>
        /// Data variable, id of the process program the operator changed
        /// </summary>
        ProcessProgramName,

        /// <summary>
        /// Data variable, see ProcessProgramChange
        /// </summary>
        ProcessProgramStatus,
    }

    /// <summary>
    /// Collection events GEM requires, sent by the library once the host enables them. Ids work like the ones of GemVariable.
    /// </summary>
    public enum GemEvent
    {
        ControlOffline = 1,

        ControlLocal,

        ControlRemote,

        ProcessStateChange,

        AlarmSet,

        AlarmClear,

        ConstantChange,

        ProcessProgramChange,

        MessageRecognition,

        SpoolingActivated,

        SpoolingDeactivated,

        SpoolTransmitFailure,
    }

    public enum ProcessProgramChange
    {
        Created = 1,

        Edited,

        Deleted,
    }
}
