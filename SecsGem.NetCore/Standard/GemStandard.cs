namespace SecsGem.NetCore
{
    /// <summary>
    /// Variables GEM requires. Add the ones you have with GemStandards, with any id, and fill the status variables with Function.ReadStandardVariableValue.
    /// The library gives the data variables a value with their event.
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
    /// Collection events GEM requires. Add the ones you have with GemStandards, the library sends them once the host enables them.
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
