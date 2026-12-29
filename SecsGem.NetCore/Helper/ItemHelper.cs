using Secs4Net;
using SecsGem.NetCore.Enum;
using System.Buffers;
using System.Globalization;

namespace SecsGem.NetCore.Helper
{
    /// <summary>
    /// SEMI E5 lets the sender choose the format of ids and values, Item.FirstValue only reads the exact one
    /// </summary>
    internal static class ItemHelper
    {
        internal const int MaxDepth = 32;

        /// <summary>
        /// Id of a variable, collection event, report or alarm
        /// </summary>
        public static SecsId ToId(this Item item) => SecsId.From(item);

        public static IEnumerable<ulong> ToULongs(this Item item)
        {
            if (item.Format is SecsFormat.Binary or SecsFormat.F4 or SecsFormat.F8) throw new NotSupportedException($"{item.Format} is not an id");
            return item.Numbers().Select(x => Convert.ToUInt64(x));
        }

        /// <summary>
        /// Value to item, see the Value property of StatusVariable for the formats
        /// </summary>
        public static Item ToItem(this object value)
        {
            return value switch
            {
                null => Item.L(),
                Item x => x,
                SecsId x => x.ToItem(),
                string x => Item.A(x),
                bool x => Item.Boolean(x),
                byte x => Item.U1(x),
                ushort x => Item.U2(x),
                uint x => Item.U4(x),
                ulong x => Item.U8(x),
                sbyte x => Item.I1(x),
                short x => Item.I2(x),
                int x => Item.I4(x),
                long x => Item.I8(x),
                float x => Item.F4(x),
                double x => Item.F8(x),
                // The runtime treats signed and unsigned arrays as the same type, so compare exactly
                Array x when x.GetType() == typeof(bool[]) => Item.Boolean((bool[])x),
                Array x when x.GetType() == typeof(byte[]) => Item.B((byte[])x),
                Array x when x.GetType() == typeof(ushort[]) => Item.U2((ushort[])x),
                Array x when x.GetType() == typeof(uint[]) => Item.U4((uint[])x),
                Array x when x.GetType() == typeof(ulong[]) => Item.U8((ulong[])x),
                Array x when x.GetType() == typeof(sbyte[]) => Item.I1((sbyte[])x),
                Array x when x.GetType() == typeof(short[]) => Item.I2((short[])x),
                Array x when x.GetType() == typeof(int[]) => Item.I4((int[])x),
                Array x when x.GetType() == typeof(long[]) => Item.I8((long[])x),
                Array x when x.GetType() == typeof(float[]) => Item.F4((float[])x),
                Array x when x.GetType() == typeof(double[]) => Item.F8((double[])x),
                System.Collections.IEnumerable x => Item.L(x.Cast<object>().Select(ToItem).ToArray()),
                _ => Item.A(Convert.ToString(value, CultureInfo.InvariantCulture))
            };
        }

        /// <summary>
        /// Item to value: a single element as itself, several as an array, a list as object[], an empty list as null
        /// </summary>
        public static object ToValue(this Item item) => item.ToValue(0);

        private static object ToValue(this Item item, int depth)
        {
            // Comes from the network, a stack overflow can not be caught
            if (depth > MaxDepth) throw new FormatException("Too many nested lists");

            return item.Format switch
            {
                SecsFormat.List => item.Count == 0 ? null : item.Items.Select(x => x.ToValue(depth + 1)).ToArray(),
                SecsFormat.ASCII or SecsFormat.JIS8 => item.GetString(),
                SecsFormat.Boolean => Elements<bool>(item),
                SecsFormat.Binary or SecsFormat.U1 => Elements<byte>(item),
                SecsFormat.U2 => Elements<ushort>(item),
                SecsFormat.U4 => Elements<uint>(item),
                SecsFormat.U8 => Elements<ulong>(item),
                SecsFormat.I1 => Elements<sbyte>(item),
                SecsFormat.I2 => Elements<short>(item),
                SecsFormat.I4 => Elements<int>(item),
                SecsFormat.I8 => Elements<long>(item),
                SecsFormat.F4 => Elements<float>(item),
                SecsFormat.F8 => Elements<double>(item),
                _ => throw new NotSupportedException($"{item.Format} is not supported")
            };
        }

        private static object Elements<T>(Item item) where T : unmanaged, IEquatable<T>
        {
            var values = item.GetMemory<T>().ToArray();
            return values.Length == 1 ? values[0] : values;
        }

        /// <summary>
        /// Convert a received value to the type of the current one
        /// </summary>
        /// <returns>False if it does not fit without changing the value</returns>
        public static bool TryConvert(object value, object current, out object result)
        {
            result = value;
            if (value == null) return false;
            if (current == null || current.GetType() == value.GetType()) return true;
            if (current is not IConvertible || value is not IConvertible) return false;

            try
            {
                result = Convert.ChangeType(value, current.GetType(), CultureInfo.InvariantCulture);
                // Too large for a float, it would become infinity
                if (result is float x && float.IsInfinity(x) && !double.IsInfinity(Convert.ToDouble(value, CultureInfo.InvariantCulture))) return false;
                // 1.5 to int would be rounded
                return value is string || current is string or bool or float or double
                    || Convert.ToDecimal(result) == Convert.ToDecimal(value);
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or InvalidCastException)
            {
                return false;
            }
        }

        /// <summary>
        /// Anything that is not a number is out of range once there is a limit, arrays are checked element by element
        /// </summary>
        public static bool IsInRange(object value, object min, object max)
        {
            if (min == null && max == null) return true;
            if (value is Array array) return array.Cast<object>().All(x => x is not Array && IsInRange(x, min, max));
            if (value is null or bool) return false;

            return double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                && !double.IsNaN(number)
                && (min == null || number >= Convert.ToDouble(min, CultureInfo.InvariantCulture))
                && (max == null || number <= Convert.ToDouble(max, CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Value in any format as text, null if it is an empty list which means unknown
        /// </summary>
        public static string ToText(this Item item)
        {
            return item.Format switch
            {
                SecsFormat.ASCII or SecsFormat.JIS8 => item.GetString(),
                SecsFormat.List when item.Count == 0 => null,
                SecsFormat.Boolean => string.Join(' ', item.GetMemory<bool>().ToArray()),
                _ => string.Join(' ', item.Numbers().Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)))
            };
        }

        /// <summary>
        /// Process program body, can be text or binary
        /// </summary>
        public static byte[] ToBytes(this Item item)
        {
            if (item.Format != SecsFormat.ASCII) return item.GetMemory<byte>().ToArray();

            // Better refused than stored damaged, the original bytes are already lost here
            var text = item.GetString();
            if (text.Contains('\uFFFD')) throw new NotSupportedException("Body is not valid in SecsGemOption.TextEncoding");
            return Item.ASCIIEncoding.GetBytes(text);
        }

        public static byte[] Encode(this Item item)
        {
            var buffer = new ArrayBufferWriter<byte>();
            item.EncodeTo(buffer);
            return buffer.WrittenSpan.ToArray();
        }

        public static Item Decode(byte[] bytes)
        {
            var buffer = new ReadOnlySequence<byte>(bytes);
            return Item.DecodeFromFullBuffer(ref buffer);
        }

        /// <summary>
        /// Never longer than the 32 characters allowed
        /// </summary>
        public static string ToSecsTime(this DateTime time, SecsTimeFormat format) => time.ToString(format switch
        {
            SecsTimeFormat.Short => "yyMMddHHmmss",
            SecsTimeFormat.Long => "yyyyMMddHHmmssff",
            _ => "yyyy-MM-ddTHH:mm:ss.fffzzz"
        }, CultureInfo.InvariantCulture);

        private static IEnumerable<object> Numbers(this Item item)
        {
            return item.Format switch
            {
                SecsFormat.Binary or SecsFormat.U1 => item.GetMemory<byte>().ToArray().Cast<object>(),
                SecsFormat.U2 => item.GetMemory<ushort>().ToArray().Cast<object>(),
                SecsFormat.U4 => item.GetMemory<uint>().ToArray().Cast<object>(),
                SecsFormat.U8 => item.GetMemory<ulong>().ToArray().Cast<object>(),
                SecsFormat.I1 => item.GetMemory<sbyte>().ToArray().Cast<object>(),
                SecsFormat.I2 => item.GetMemory<short>().ToArray().Cast<object>(),
                SecsFormat.I4 => item.GetMemory<int>().ToArray().Cast<object>(),
                SecsFormat.I8 => item.GetMemory<long>().ToArray().Cast<object>(),
                SecsFormat.F4 => item.GetMemory<float>().ToArray().Cast<object>(),
                SecsFormat.F8 => item.GetMemory<double>().ToArray().Cast<object>(),
                _ => throw new NotSupportedException($"{item.Format} is not a number")
            };
        }
    }
}
