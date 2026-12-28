namespace SecsGem.NetCore.Event.Common
{
    public enum SecsGemEventType
    {
        Init,

        Stop,

        SetTime,

        GetStatusVariable,

        GetDataVariable,

        GetEquipmentConstant,

        SetEquipmentConstant,

        CommandExecute,

        TerminalDisplay,

        StateChange,

        OrphanMessage,

        Error,

        Alarm,

        CollectionEvent,

        NotifyException,

        ProcessProgram,

        TraceData,

        Message,
    }

    public abstract class SecsGemEvent
    {
        public abstract SecsGemEventType Event { get; }

        /// <summary>
        /// The event handler threw, its answer can not be trusted
        /// </summary>
        internal bool Failed { get; set; }
    }

    public abstract class SecsGemEvent<TParam> : SecsGemEvent
    {
        public TParam Params { get; set; }
    }
}