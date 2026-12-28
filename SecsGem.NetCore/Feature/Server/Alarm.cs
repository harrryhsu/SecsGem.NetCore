namespace SecsGem.NetCore.Feature.Server
{
    public class Alarm : IAlarm
    {
        public SecsId Id { get; init; }

        public string Description { get; set; }

        /// <summary>
        /// If the host wants to be notified
        /// </summary>
        public bool Enabled { get; set; }

        /// <summary>
        /// True while the alarm is set, false once it is cleared
        /// </summary>
        public bool Active { get; set; }

        /// <summary>
        /// Category of ALCD, 0 to 127
        /// </summary>
        public byte Code { get; set; }

        /// <summary>
        /// Collection event sent when the alarm is set, the standard AlarmSet event if empty
        /// </summary>
        public SecsId SetEventId { get; init; }

        /// <summary>
        /// Collection event sent when the alarm is cleared, the standard AlarmClear event if empty
        /// </summary>
        public SecsId ClearEventId { get; init; }

        /// <summary>
        /// ALCD as it is sent: bit 8 while the alarm is set, plus the Code
        /// </summary>
        public byte Alcd => (byte)((Active ? 0x80 : 0) | (Code & 0x7F));

        internal Alarm Copy() => (Alarm)MemberwiseClone();
    }
}
