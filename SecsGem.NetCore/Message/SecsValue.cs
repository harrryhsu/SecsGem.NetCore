using Secs4Net;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SecsGem.NetCore
{
    /// <summary>
    /// A value as SECS-II sends it, with its format. Set it from a C# value: string as ASCII, bool as BOOLEAN, byte[] as Binary,
    /// byte as U1, ushort as U2, uint as U4, ulong as U8, sbyte as I1, short as I2, int as I4, long as I8, float as F4, double as F8,
    /// arrays of those as arrays of their format, a SecsId in its own format.
    /// Or build it like SEMI E5 writes it: L, A, B, U4 and so on. The default is an empty list, which GEM reads as unknown, and so is null.
    /// Read it with ToInt32, ToDouble, ToText, Items and value[i]: they convert from any format the value fits in exactly,
    /// and throw SecsValueException, an InvalidCastException, if it does not.
    /// </summary>
    [JsonConverter(typeof(SecsValueJson))]
    public readonly struct SecsValue : IEquatable<SecsValue>
    {
        private static readonly Item Empty = Item.L();

        private readonly Item _item;

        // SECS-II sends one element and an array of one the same way, only C# knows the difference
        private readonly bool _array;

        internal SecsValue(Item item, bool array = false)
        {
            _item = item;
            _array = array;
        }

        internal Item Item => _item ?? Empty;

        public ItemFormat Format => (ItemFormat)(int)Item.Format;

        /// <summary>
        /// Elements, characters of a text or items of a list
        /// </summary>
        public int Count => Item.Count;

        /// <summary>
        /// An empty list, the value is unknown
        /// </summary>
        public bool IsEmpty => Format == ItemFormat.List && Count == 0;

        /// <summary>
        /// Made from a C# array, Binary or other than one element, so an equipment constant takes any number of elements
        /// </summary>
        internal bool IsArray => _array || Format == ItemFormat.Binary || (Format is not (ItemFormat.List or ItemFormat.ASCII or ItemFormat.JIS8) && Count != 1);

        /// <summary>
        /// Items of a list
        /// </summary>
        /// <exception cref="SecsValueException">It is not a list</exception>
        public IReadOnlyList<SecsValue> Items => Format == ItemFormat.List
            ? Item.Items.Select(x => new SecsValue(x)).ToArray()
            : throw new SecsValueException($"{Format} is not a list");

        /// <summary>
        /// Item of a list
        /// </summary>
        /// <exception cref="SecsValueException">It is not a list, or it has no item at index</exception>
        // Item is taken by the item it wraps
        [System.Runtime.CompilerServices.IndexerName("At")]
        public SecsValue this[int index] => Format == ItemFormat.List && index >= 0 && index < Count
            ? new(Item[index])
            : throw new SecsValueException(Format == ItemFormat.List ? $"A list of {Count} has no item {index}" : $"{Format} is not a list");

        #region Create

        public static SecsValue L(params SecsValue[] items) => FromNetwork(Item.L(items.Select(x => x.Item).ToArray()));

        public static SecsValue L(IEnumerable<SecsValue> items) => L(items.ToArray());

        public static SecsValue A(string text) => new(Item.A(text ?? ""));

        /// <summary>
        /// JIS8 text, a string is ASCII
        /// </summary>
        public static SecsValue J(string text) => new(Item.J(text ?? ""));

        public static SecsValue B(params byte[] values) => new(Item.B(values));

        public static SecsValue Boolean(params bool[] values) => new(Item.Boolean(values));

        public static SecsValue U1(params byte[] values) => new(Item.U1(values));

        public static SecsValue U2(params ushort[] values) => new(Item.U2(values));

        public static SecsValue U4(params uint[] values) => new(Item.U4(values));

        public static SecsValue U8(params ulong[] values) => new(Item.U8(values));

        public static SecsValue I1(params sbyte[] values) => new(Item.I1(values));

        public static SecsValue I2(params short[] values) => new(Item.I2(values));

        public static SecsValue I4(params int[] values) => new(Item.I4(values));

        public static SecsValue I8(params long[] values) => new(Item.I8(values));

        public static SecsValue F4(params float[] values) => new(Item.F4(values));

        public static SecsValue F8(params double[] values) => new(Item.F8(values));

        public static implicit operator SecsValue(SecsId id) => new(id.ToItem());

        public static implicit operator SecsValue(string x) => x == null ? default : new(Item.A(x));

        public static implicit operator SecsValue(bool x) => new(Item.Boolean(x));

        public static implicit operator SecsValue(byte x) => new(Item.U1(x));

        public static implicit operator SecsValue(ushort x) => new(Item.U2(x));

        public static implicit operator SecsValue(uint x) => new(Item.U4(x));

        public static implicit operator SecsValue(ulong x) => new(Item.U8(x));

        public static implicit operator SecsValue(sbyte x) => new(Item.I1(x));

        public static implicit operator SecsValue(short x) => new(Item.I2(x));

        public static implicit operator SecsValue(int x) => new(Item.I4(x));

        public static implicit operator SecsValue(long x) => new(Item.I8(x));

        public static implicit operator SecsValue(float x) => new(Item.F4(x));

        public static implicit operator SecsValue(double x) => new(Item.F8(x));

        public static implicit operator SecsValue(bool[] x) => x == null ? default : new(Item.Boolean(x), true);

        public static implicit operator SecsValue(byte[] x) => x == null ? default : new(Item.B(x), true);

        public static implicit operator SecsValue(ushort[] x) => x == null ? default : new(Item.U2(x), true);

        public static implicit operator SecsValue(uint[] x) => x == null ? default : new(Item.U4(x), true);

        public static implicit operator SecsValue(ulong[] x) => x == null ? default : new(Item.U8(x), true);

        public static implicit operator SecsValue(sbyte[] x) => x == null ? default : new(Item.I1(x), true);

        public static implicit operator SecsValue(short[] x) => x == null ? default : new(Item.I2(x), true);

        public static implicit operator SecsValue(int[] x) => x == null ? default : new(Item.I4(x), true);

        public static implicit operator SecsValue(long[] x) => x == null ? default : new(Item.I8(x), true);

        public static implicit operator SecsValue(float[] x) => x == null ? default : new(Item.F4(x), true);

        public static implicit operator SecsValue(double[] x) => x == null ? default : new(Item.F8(x), true);

        #endregion

        #region Read

        /// <summary>
        /// Text as it is, numbers and booleans as invariant text separated by spaces, null for a list or unknown. Never throws, so it suits checking what the host sent.
        /// </summary>
        public string ToText() => Format == ItemFormat.List ? null : Item.ToText();

        /// <summary>
        /// Text of what was received, null for an empty list
        /// </summary>
        /// <exception cref="SecsValueException">A list with items</exception>
        internal string ReadText() => Read(ItemHelper.ToText);

        public bool ToBoolean() => Single<bool>();

        public byte ToByte() => Single<byte>();

        public ushort ToUInt16() => Single<ushort>();

        public uint ToUInt32() => Single<uint>();

        public ulong ToUInt64() => Single<ulong>();

        public sbyte ToSByte() => Single<sbyte>();

        public short ToInt16() => Single<short>();

        public int ToInt32() => Single<int>();

        public long ToInt64() => Single<long>();

        public float ToSingle() => Single<float>();

        public double ToDouble() => Single<double>();

        /// <summary>
        /// Every element converted to T, a text is one element
        /// </summary>
        /// <exception cref="SecsValueException">It is a list, or an element does not fit T</exception>
        public T[] ToArray<T>()
        {
            var format = Format;
            return Elements().Select(x => TryConvert(x, typeof(T), out var result)
                ? (T)result
                : throw new SecsValueException($"{format} {x} does not fit {typeof(T).Name}")).ToArray();
        }

        private T Single<T>()
        {
            var values = ToArray<T>();
            return values.Length == 1 ? values[0] : throw new SecsValueException($"{Format} with {values.Length} elements is not a single value");
        }

        /// <summary>
        /// Id of a variable, collection event, report or alarm
        /// </summary>
        internal SecsId ToId() => Read(SecsId.From);

        /// <summary>
        /// Ids of S5F5 as an array, as a flat list or as a single text
        /// </summary>
        internal List<SecsId> ToIds() => Read(SecsId.FromMany);

        internal ulong[] ToULongs() => Read(x => x.ToULongs().ToArray());

        /// <summary>
        /// One whole number in any integer format
        /// </summary>
        internal ulong ToULong() => Read(x => x.ToULongs().Single());

        /// <summary>
        /// Value as text, throws SecsValueException if it is a list (including empty)
        /// </summary>
        internal string ReadRequiredText() => ReadText() ?? throw new SecsValueException($"{Format} is not text");

        /// <summary>
        /// Process program body, can be text or binary
        /// </summary>
        internal byte[] ToBytes() => Read(ItemHelper.ToBytes);

        /// <summary>
        /// Only the item is read in here, so what fails is its shape, not the code that called
        /// </summary>
        private T Read<T>(Func<Item, T> read)
        {
            try
            {
                return read(Item);
            }
            catch (Exception ex) when (ex is not SecsValueException and (NotSupportedException or IndexOutOfRangeException or InvalidCastException
                or FormatException or OverflowException or ArgumentException or InvalidOperationException))
            {
                throw new SecsValueException($"{Format} {this}: {ex.Message}", ex);
            }
        }

        #endregion

        #region Wire

        /// <summary>
        /// Process wide in secs4net, its default is 7 bit ASCII which turns "°C" into "?C"
        /// </summary>
        internal static System.Text.Encoding TextEncoding { set => Item.ASCIIEncoding = value; }

        /// <summary>
        /// Ids of S5F5, numbers as an array and a list if there is text since that has no array
        /// </summary>
        internal static SecsValue FromIds(IEnumerable<SecsId> ids) => new(SecsId.ToItem(ids));

        internal byte[] Encode() => Item.Encode();

        internal static SecsValue Decode(byte[] bytes) => FromNetwork(ItemHelper.Decode(bytes));

        /// <summary>
        /// Wrap what came from the network or is built, nested lists are limited: code that walks them would overflow the stack, which can not be caught
        /// </summary>
        /// <exception cref="SecsValueException">Too many nested lists</exception>
        internal static SecsValue FromNetwork(Item item)
        {
            CheckDepth(item, 0);
            return new(item);
        }

        private static void CheckDepth(Item item, int depth)
        {
            if (depth > ItemHelper.MaxDepth) throw new SecsValueException("Too many nested lists");
            if (item.Format == Secs4Net.SecsFormat.List) foreach (var x in item.Items) CheckDepth(x, depth + 1);
        }

        #endregion

        #region Equipment constants

        /// <summary>
        /// Convert a value from the host to the format of the current one. A single value takes one element, an array any number,
        /// a list stays as it is, anything goes if there is no current value.
        /// </summary>
        /// <returns>False if it does not fit without changing the value</returns>
        internal bool TryConvertTo(SecsValue current, out SecsValue result)
        {
            result = this;
            if (IsEmpty) return false;
            if (current.IsEmpty) return true;
            if (Format == ItemFormat.List || current.Format == ItemFormat.List) return Format == current.Format;

            var values = Elements();
            if (!current.IsArray && values.Length != 1) return false;

            var type = ElementType(current.Format);
            var converted = new object[values.Length];
            for (var i = 0; i < values.Length; i++)
            {
                if (!TryConvert(values[i], type, out converted[i])) return false;
            }
            result = new(Create(current.Format, converted), current.IsArray);
            return true;
        }

        /// <summary>
        /// Anything that is not a number is out of range once there is a limit, arrays are checked element by element
        /// </summary>
        internal bool IsInRange(SecsValue min, SecsValue max)
        {
            if (min.IsEmpty && max.IsEmpty) return true;
            if (Format is ItemFormat.List or ItemFormat.Boolean) return false;

            var low = min.IsEmpty ? double.NegativeInfinity : min.ToDouble();
            var high = max.IsEmpty ? double.PositiveInfinity : max.ToDouble();
            return Elements().All(x =>
                double.TryParse(Convert.ToString(x, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                && !double.IsNaN(number) && number >= low && number <= high);
        }

        #endregion

        public bool Equals(SecsValue other) => Format == other.Format && Encode().AsSpan().SequenceEqual(other.Encode());

        public override bool Equals(object obj) => obj is SecsValue other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Format, Count);

        public static bool operator ==(SecsValue left, SecsValue right) => left.Equals(right);

        public static bool operator !=(SecsValue left, SecsValue right) => !left.Equals(right);

        /// <summary>
        /// ToText, a list as L[count]. For logs, never throws.
        /// </summary>
        public override string ToString() => ToText() ?? (IsEmpty ? "" : $"L[{Count}]");

        /// <exception cref="SecsValueException">It is a list</exception>
        private object[] Elements() => Format switch
        {
            ItemFormat.List => throw new SecsValueException("A list has no elements of one type, use Items"),
            ItemFormat.ASCII or ItemFormat.JIS8 => new object[] { Item.GetString() },
            ItemFormat.Boolean => Item.GetMemory<bool>().ToArray().Cast<object>().ToArray(),
            _ => Item.Numbers().ToArray()
        };

        private static Type ElementType(ItemFormat format) => format switch
        {
            ItemFormat.ASCII or ItemFormat.JIS8 => typeof(string),
            ItemFormat.Boolean => typeof(bool),
            ItemFormat.Binary or ItemFormat.U1 => typeof(byte),
            ItemFormat.U2 => typeof(ushort),
            ItemFormat.U4 => typeof(uint),
            ItemFormat.U8 => typeof(ulong),
            ItemFormat.I1 => typeof(sbyte),
            ItemFormat.I2 => typeof(short),
            ItemFormat.I4 => typeof(int),
            ItemFormat.I8 => typeof(long),
            ItemFormat.F4 => typeof(float),
            ItemFormat.F8 => typeof(double),
            _ => throw new NotSupportedException($"{format} is not supported")
        };

        private static Item Create(ItemFormat format, object[] values) => format switch
        {
            ItemFormat.ASCII => Item.A((string)values[0]),
            ItemFormat.JIS8 => Item.J((string)values[0]),
            ItemFormat.Boolean => Item.Boolean(values.Cast<bool>().ToArray()),
            ItemFormat.Binary => Item.B(values.Cast<byte>().ToArray()),
            ItemFormat.U1 => Item.U1(values.Cast<byte>().ToArray()),
            ItemFormat.U2 => Item.U2(values.Cast<ushort>().ToArray()),
            ItemFormat.U4 => Item.U4(values.Cast<uint>().ToArray()),
            ItemFormat.U8 => Item.U8(values.Cast<ulong>().ToArray()),
            ItemFormat.I1 => Item.I1(values.Cast<sbyte>().ToArray()),
            ItemFormat.I2 => Item.I2(values.Cast<short>().ToArray()),
            ItemFormat.I4 => Item.I4(values.Cast<int>().ToArray()),
            ItemFormat.I8 => Item.I8(values.Cast<long>().ToArray()),
            ItemFormat.F4 => Item.F4(values.Cast<float>().ToArray()),
            ItemFormat.F8 => Item.F8(values.Cast<double>().ToArray()),
            _ => throw new NotSupportedException($"{format} is not supported")
        };

        /// <returns>False if it does not fit without changing the value</returns>
        private static bool TryConvert(object value, Type type, out object result)
        {
            result = value;
            if (value.GetType() == type) return true;

            try
            {
                if (type == typeof(bool) && value is not string)
                {
                    if (value is float f && (float.IsNaN(f) || float.IsInfinity(f))) return false;
                    if (value is double d && (double.IsNaN(d) || double.IsInfinity(d))) return false;
                    var n = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
                    if (n is not (0m or 1m)) return false;
                    result = n == 1m;
                    return true;
                }
                if (value is bool && type != typeof(string)) return false;
                result = Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
                // Too large for a float, it would become infinity
                if (result is float x && float.IsInfinity(x) && !double.IsInfinity(Convert.ToDouble(value, CultureInfo.InvariantCulture))) return false;
                // 1.5 to int would be rounded
                return value is string || type == typeof(string) || type == typeof(float) || type == typeof(double)
                    || Convert.ToDecimal(result) == Convert.ToDecimal(value);
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or InvalidCastException)
            {
                return false;
            }
        }
    }

    /// <summary>
    /// A value or id with the SECS format it is sent in: {"format":"U4","value":5}, {"format":"F8","value":[1.5,2]},
    /// {"format":"List","value":[{"format":"ASCII","value":"x"}]}. A single value is written as itself, an array of one as [x], Binary as base64.
    /// </summary>
    internal sealed class SecsValueJson : JsonConverter<SecsValue>
    {
        public override void Write(Utf8JsonWriter writer, SecsValue value, JsonSerializerOptions options)
        {
            var item = value.Item;
            object plain = value.Format switch
            {
                ItemFormat.List => value.Items.ToArray(),
                ItemFormat.ASCII or ItemFormat.JIS8 => item.GetString(),
                ItemFormat.Binary => item.GetMemory<byte>().ToArray(),
                ItemFormat.Boolean => item.GetMemory<bool>().ToArray().Cast<object>().ToArray(),
                // Boxed, so U1 is numbers and not base64 like a byte[]
                _ => item.Numbers().ToArray()
            };
            if (plain is object[] { Length: 1 } one && !value.IsArray) plain = one[0];

            writer.WriteStartObject();
            writer.WritePropertyName("format");
            JsonSerializer.Serialize(writer, value.Format, options);
            writer.WritePropertyName("value");
            JsonSerializer.Serialize(writer, plain, options);
            writer.WriteEndObject();
        }

        public override SecsValue Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var json = JsonElement.ParseValue(ref reader);
            var format = json.GetProperty("format").Deserialize<ItemFormat>(options);
            var value = json.GetProperty("value");

            T[] Elements<T>() => value.ValueKind == JsonValueKind.Array
                // One by one, as T[] a byte[] would be read as base64
                ? value.EnumerateArray().Select(x => x.Deserialize<T>(options)).ToArray()
                : new[] { value.Deserialize<T>(options) };

            var item = format switch
            {
                ItemFormat.List => SecsValue.L(value.Deserialize<SecsValue[]>(options)),
                ItemFormat.ASCII => SecsValue.A(value.GetString()),
                ItemFormat.JIS8 => SecsValue.J(value.GetString()),
                ItemFormat.Binary => SecsValue.B(value.GetBytesFromBase64()),
                ItemFormat.Boolean => SecsValue.Boolean(Elements<bool>()),
                ItemFormat.U1 => SecsValue.U1(Elements<byte>()),
                ItemFormat.U2 => SecsValue.U2(Elements<ushort>()),
                ItemFormat.U4 => SecsValue.U4(Elements<uint>()),
                ItemFormat.U8 => SecsValue.U8(Elements<ulong>()),
                ItemFormat.I1 => SecsValue.I1(Elements<sbyte>()),
                ItemFormat.I2 => SecsValue.I2(Elements<short>()),
                ItemFormat.I4 => SecsValue.I4(Elements<int>()),
                ItemFormat.I8 => SecsValue.I8(Elements<long>()),
                ItemFormat.F4 => SecsValue.F4(Elements<float>()),
                ItemFormat.F8 => SecsValue.F8(Elements<double>()),
                _ => throw new JsonException($"{format} is not supported")
            };
            // Checked like a value from the host
            return new(SecsValue.FromNetwork(item.Item).Item, format != ItemFormat.List && value.ValueKind == JsonValueKind.Array);
        }
    }
}
