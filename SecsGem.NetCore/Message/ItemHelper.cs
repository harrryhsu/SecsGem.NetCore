using Secs4Net;
using SecsGem.NetCore.Standard;
using System.Buffers;
using System.Globalization;

namespace SecsGem.NetCore
{
    // Only SecsValue and SecsId read items, the rest of the library reads SecsValue
    using RawFormat = Secs4Net.SecsFormat;

    /// <summary>
    /// SEMI E5 lets the sender choose the format of ids and values, Item.FirstValue only reads the exact one
    /// </summary>
    internal static class ItemHelper
    {
        internal const int MaxDepth = 32;

        public static IEnumerable<ulong> ToULongs(this Item item)
        {
            if (item.Format is RawFormat.Binary or RawFormat.F4 or RawFormat.F8) throw new NotSupportedException($"{item.Format} is not an id");
            return item.Numbers().Select(x => Convert.ToUInt64(x));
        }

        /// <summary>
        /// Value in any format as text, null if it is an empty list which means unknown
        /// </summary>
        public static string ToText(this Item item)
        {
            return item.Format switch
            {
                RawFormat.ASCII or RawFormat.JIS8 => item.GetString(),
                RawFormat.List when item.Count == 0 => null,
                RawFormat.Boolean => string.Join(' ', item.GetMemory<bool>().ToArray()),
                _ => string.Join(' ', item.Numbers().Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)))
            };
        }

        /// <summary>
        /// Process program body, can be text or binary
        /// </summary>
        public static byte[] ToBytes(this Item item)
        {
            if (item.Format != RawFormat.ASCII) return item.GetMemory<byte>().ToArray();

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

        internal static IEnumerable<object> Numbers(this Item item)
        {
            return item.Format switch
            {
                RawFormat.Binary or RawFormat.U1 => item.GetMemory<byte>().ToArray().Cast<object>(),
                RawFormat.U2 => item.GetMemory<ushort>().ToArray().Cast<object>(),
                RawFormat.U4 => item.GetMemory<uint>().ToArray().Cast<object>(),
                RawFormat.U8 => item.GetMemory<ulong>().ToArray().Cast<object>(),
                RawFormat.I1 => item.GetMemory<sbyte>().ToArray().Cast<object>(),
                RawFormat.I2 => item.GetMemory<short>().ToArray().Cast<object>(),
                RawFormat.I4 => item.GetMemory<int>().ToArray().Cast<object>(),
                RawFormat.I8 => item.GetMemory<long>().ToArray().Cast<object>(),
                RawFormat.F4 => item.GetMemory<float>().ToArray().Cast<object>(),
                RawFormat.F8 => item.GetMemory<double>().ToArray().Cast<object>(),
                _ => throw new NotSupportedException($"{item.Format} is not a number")
            };
        }
    }
}
