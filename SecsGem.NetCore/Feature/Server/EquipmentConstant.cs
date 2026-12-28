namespace SecsGem.NetCore.Feature.Server
{
    public class EquipmentConstant : Variable
    {
        public string Name { get; set; }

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