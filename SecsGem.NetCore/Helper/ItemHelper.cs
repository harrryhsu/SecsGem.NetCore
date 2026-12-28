using Secs4Net;
using System.Globalization;

namespace SecsGem.NetCore.Helper
{
    /// <summary>
    /// SEMI E5 lets the sender choose the format of ids and values, Item.FirstValue only reads the exact one
    /// </summary>
    internal static class ItemHelper
    {
        /// <summary>
        /// Id in any integer format
        /// </summary>
        public static uint ToUInt(this Item item) => item.ToUInts().First();

        /// <summary>
        /// Ids as an array or as a list
        /// </summary>
        public static uint[] ToUInts(this Item item)
        {
            return item.Format == SecsFormat.List
                ? item.Items.Select(ToUInt).ToArray()
                : item.Numbers().Select(x => Convert.ToUInt32(x)).ToArray();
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
            return item.Format == SecsFormat.ASCII
                ? Item.ASCIIEncoding.GetBytes(item.GetString())
                : item.GetMemory<byte>().ToArray();
        }

        /// <summary>
        /// Extended time format, limited to 32 characters
        /// </summary>
        public static string ToSecsTime(this DateTime time) => time.ToString("yyyy-MM-ddTHH:mm:ss.fffzzz", CultureInfo.InvariantCulture);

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
