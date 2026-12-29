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
        /// Value from the network. Nested lists are limited, code that walks them would overflow the stack, which can not be caught.
        /// </summary>
        /// <exception cref="FormatException">Too many nested lists</exception>
        public static SecsValue ToSecsValue(this Item item)
        {
            CheckDepth(item, 0);
            return new(item);
        }

        private static void CheckDepth(Item item, int depth)
        {
            if (depth > MaxDepth) throw new FormatException("Too many nested lists");
            if (item.Format == SecsFormat.List) foreach (var x in item.Items) CheckDepth(x, depth + 1);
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

        internal static IEnumerable<object> Numbers(this Item item)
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
