namespace SecsGem.NetCore.Feature.Server
{
    public class EquipmentConstant
    {
        public uint Id { get; set; }

        public string Name { get; set; }

        /// <summary>
        /// Sent in the format of its type: string as A, bool as BOOLEAN, int as I4, uint as U4, double as F8, byte[] as B,
        /// object[] as a list and so on, a Secs4Net.Item is sent as it is, S2F15 converts to this type
        /// </summary>
        public object Value { get; set; }

        /// <summary>
        /// Smallest number S2F15 accepts, null for no limit
        /// </summary>
        public object Min { get; set; }

        /// <summary>
        /// Largest number S2F15 accepts, null for no limit
        /// </summary>
        public object Max { get; set; }

        public object Default { get; set; }

        public string Unit { get; set; }
    }
}