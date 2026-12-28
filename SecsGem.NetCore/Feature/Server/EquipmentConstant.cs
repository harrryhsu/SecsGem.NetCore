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

        /// <returns>False if the value does not fit the type or the limits</returns>
        internal bool TryConvert(object value, out object result)
        {
            return ItemHelper.TryConvert(value, Value ?? Default ?? Min ?? Max, out result) && ItemHelper.IsInRange(result, Min, Max);
        }
    }
}