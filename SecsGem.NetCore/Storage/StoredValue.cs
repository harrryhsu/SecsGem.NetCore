using Secs4Net;
using SecsGem.NetCore.Helper;
using System.Text.Json;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Storage
{
    /// <summary>
    /// A value or id with the SECS format it is sent in: {"format":"U4","value":5}, {"format":"F8","value":[1.5,2]},
    /// {"format":"List","value":[{"format":"ASCII","value":"x"}]}. One element is written as itself, Binary as base64.
    /// </summary>
    internal sealed record StoredValue(SecsFormat Format, JsonElement Value)
    {
        /// <param name="value">Anything Variable.Value can be, or a SecsId</param>
        public static StoredValue From(object value)
        {
            var item = value.ToItem();
            var plain = item.Format switch
            {
                SecsFormat.List => item.Items.Select(From).ToArray(),
                SecsFormat.ASCII or SecsFormat.JIS8 => item.GetString(),
                SecsFormat.Binary => item.GetMemory<byte>().ToArray(),
                _ => item.ToValue()
            };
            // U1 as numbers, byte[] would be base64. Compared exactly since sbyte[] is byte[] to the runtime.
            if (item.Format == SecsFormat.U1 && plain.GetType() == typeof(byte[])) plain = ((byte[])plain).Select(x => (int)x).ToArray();
            return new(item.Format, JsonSerializer.SerializeToElement(plain, ServerSettings.Json));
        }

        public Item ToItem() => Format switch
        {
            SecsFormat.List => L(Value.Deserialize<StoredValue[]>(ServerSettings.Json).Select(x => x.ToItem()).ToArray()),
            SecsFormat.ASCII => A(Value.GetString()),
            SecsFormat.JIS8 => J(Value.GetString()),
            SecsFormat.Binary => B(Value.GetBytesFromBase64()),
            SecsFormat.Boolean => Item.Boolean(Elements<bool>()),
            SecsFormat.U1 => U1(Elements<byte>()),
            SecsFormat.U2 => U2(Elements<ushort>()),
            SecsFormat.U4 => U4(Elements<uint>()),
            SecsFormat.U8 => U8(Elements<ulong>()),
            SecsFormat.I1 => I1(Elements<sbyte>()),
            SecsFormat.I2 => I2(Elements<short>()),
            SecsFormat.I4 => I4(Elements<int>()),
            SecsFormat.I8 => I8(Elements<long>()),
            SecsFormat.F4 => F4(Elements<float>()),
            SecsFormat.F8 => F8(Elements<double>()),
            _ => throw new JsonException($"{Format} is not supported")
        };

        /// <summary>
        /// Like a value S2F15 sets: one element is itself, an empty list is null
        /// </summary>
        public object ToValue() => ToItem().ToValue();

        public SecsId ToId() => ToItem().ToId();

        private T[] Elements<T>()
        {
            // One by one, as T[] a byte[] would be read as base64
            return Value.ValueKind == JsonValueKind.Array
                ? Value.EnumerateArray().Select(x => x.Deserialize<T>(ServerSettings.Json)).ToArray()
                : new[] { Value.Deserialize<T>(ServerSettings.Json) };
        }
    }
}
