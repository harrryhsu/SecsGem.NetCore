namespace SecsGem.NetCore.Feature.Server
{
    public class EquipmentConstant : Variable, IEquipmentConstant
    {
        /// <summary>
        /// Smallest number S2F15 accepts, unknown for no limit
        /// </summary>
        public SecsValue Min { get; set; }

        /// <summary>
        /// Largest number S2F15 accepts, unknown for no limit
        /// </summary>
        public SecsValue Max { get; set; }

        public SecsValue Default { get; set; }

        private SecsValue _value;

        /// <summary>
        /// Default while it was never set
        /// </summary>
        public override SecsValue Value
        {
            get => _value.IsEmpty ? Default : _value;
            set => _value = value;
        }

        internal EquipmentConstant CopyWith(SecsValue value)
        {
            var copy = (EquipmentConstant)Copy();
            copy.Value = value;
            return copy;
        }

        /// <inheritdoc/>
        public bool IsValid(SecsValue value, out SecsValue converted)
        {
            var current = new[] { Value, Min, Max }.FirstOrDefault(x => !x.IsEmpty);
            return value.TryConvertTo(current, out converted) && converted.IsInRange(Min, Max);
        }
    }
}