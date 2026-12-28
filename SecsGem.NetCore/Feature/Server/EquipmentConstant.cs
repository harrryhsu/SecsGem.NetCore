using SecsGem.NetCore.Helper;

namespace SecsGem.NetCore.Feature.Server
{
    public class EquipmentConstant : Variable, IEquipmentConstant
    {
        /// <summary>
        /// Smallest number S2F15 accepts, null for no limit
        /// </summary>
        public object Min { get; set; }

        /// <summary>
        /// Largest number S2F15 accepts, null for no limit
        /// </summary>
        public object Max { get; set; }

        public object Default { get; set; }

        internal EquipmentConstant CopyWith(object value)
        {
            var copy = (EquipmentConstant)Copy();
            copy.Value = value;
            return copy;
        }

        /// <inheritdoc/>
        public bool IsValid(object value, out object converted)
        {
            return ItemHelper.TryConvert(value, Value ?? Default ?? Min ?? Max, out converted) && ItemHelper.IsInRange(converted, Min, Max);
        }
    }
}