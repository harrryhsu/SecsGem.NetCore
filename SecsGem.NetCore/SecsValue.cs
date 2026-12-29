using Secs4Net;
using SecsGem.NetCore.Helper;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using static Secs4Net.Item;

namespace SecsGem.NetCore
{
    /// <summary>
    /// A value as SECS-II sends it, with its format. Set it from a C# value: string as ASCII, bool as BOOLEAN, byte[] as Binary,
    /// byte as U1, ushort as U2, uint as U4, ulong as U8, sbyte as I1, short as I2, int as I4, long as I8, float as F4, double as F8,
    /// arrays of those as arrays of their format, a SecsId in its own format and a Secs4Net.Item as it is.
    /// Use List, U1 and J for what has no C# type. The default is an empty list, which GEM reads as unknown, and so is null.
    /// Read it with ToInt32, ToDouble, ToText and so on: they convert from any format the value fits in exactly, and throw InvalidCastException if it does not.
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

        internal SecsId ToId() => Item.ToId();

        public SecsFormat Format => Item.Format;

        /// <summary>
        /// Elements, characters of a text or items of a list
        /// </summary>
        public int Count => Item.Count;

        /// <summary>
        /// An empty list, the value is unknown
        /// </summary>
        public bool IsEmpty => Format == SecsFormat.List && Count == 0;

        /// <summary>
        /// Made from a C# array, Binary or other than one element, so an equipment constant takes any number of elements
        /// </summary>
        internal bool IsArray => _array || Format == SecsFormat.Binary || (Format is not (SecsFormat.List or SecsFormat.ASCII or SecsFormat.JIS8) && Count != 1);

        /// <summary>
        /// Items of a list
        /// </summary>
        /// <exception cref="InvalidCastException">It is not a list</exception>
        public IReadOnlyList<SecsValue> Items => Format == SecsFormat.List
            ? Item.Items.Select(x => new SecsValue(x)).ToArray()
            : throw new InvalidCastException($"{Format} is not a list");

        #region Create

        public static SecsValue List(params SecsValue[] items) => new(Item.L(items.Select(x => x.Item).ToArray()));

        public static SecsValue List(IEnumerable<SecsValue> items) => List(items.ToArray());

        /// <summary>
        /// U1, a byte[] is Binary
        /// </summary>
        public static SecsValue U1(params byte[] values) => new(Item.U1(values));

        /// <summary>
        /// JIS8 text, a string is ASCII
        /// </summary>
        public static SecsValue J(string text) => text == null ? default : new(Item.J(text));

        public static implicit operator SecsValue(Item item) => new(item);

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
        public string ToText() => Format == SecsFormat.List ? null : Item.ToText();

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
        /// <exception cref="InvalidCastException">It is a list, or an element does not fit T</exception>
        public T[] ToArray<T>()
        {
            var format = Format;
            return Elements().Select(x => TryConvert(x, typeof(T), out var result)
                ? (T)result
                : throw new InvalidCastException($"{format} {x} does not fit {typeof(T).Name}")).ToArray();
        }

        private T Single<T>()
        {
            var values = ToArray<T>();
            return values.Length == 1 ? values[0] : throw new InvalidCastException($"{Format} with {values.Length} elements is not a single value");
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
            if (Format == SecsFormat.List || current.Format == SecsFormat.List) return Format == current.Format;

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
            if (Format is SecsFormat.List or SecsFormat.Boolean) return false;

            var low = min.IsEmpty ? double.NegativeInfinity : min.ToDouble();
            var high = max.IsEmpty ? double.PositiveInfinity : max.ToDouble();
            return Elements().All(x =>
                double.TryParse(Convert.ToString(x, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
                && !double.IsNaN(number) && number >= low && number <= high);
        }

        #endregion

        public bool Equals(SecsValue other) => Format == other.Format && Item.Encode().AsSpan().SequenceEqual(other.Item.Encode());

        public override bool Equals(object obj) => obj is SecsValue other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(Format, Count);

        public static bool operator ==(SecsValue left, SecsValue right) => left.Equals(right);

        public static bool operator !=(SecsValue left, SecsValue right) => !left.Equals(right);

        /// <summary>
        /// ToText, a list as L[count]. For logs, never throws.
        /// </summary>
        public override string ToString() => ToText() ?? (IsEmpty ? "" : $"L[{Count}]");

        /// <exception cref="InvalidCastException">It is a list</exception>
        private object[] Elements() => Format switch
        {
            SecsFormat.List => throw new InvalidCastException("A list has no elements of one type, use Items"),
            SecsFormat.ASCII or SecsFormat.JIS8 => new object[] { Item.GetString() },
            SecsFormat.Boolean => Item.GetMemory<bool>().ToArray().Cast<object>().ToArray(),
            _ => Item.Numbers().ToArray()
        };

        private static Type ElementType(SecsFormat format) => format switch
        {
            SecsFormat.ASCII or SecsFormat.JIS8 => typeof(string),
            SecsFormat.Boolean => typeof(bool),
            SecsFormat.Binary or SecsFormat.U1 => typeof(byte),
            SecsFormat.U2 => typeof(ushort),
            SecsFormat.U4 => typeof(uint),
            SecsFormat.U8 => typeof(ulong),
            SecsFormat.I1 => typeof(sbyte),
            SecsFormat.I2 => typeof(short),
            SecsFormat.I4 => typeof(int),
            SecsFormat.I8 => typeof(long),
            SecsFormat.F4 => typeof(float),
            SecsFormat.F8 => typeof(double),
            _ => throw new NotSupportedException($"{format} is not supported")
        };

        private static Item Create(SecsFormat format, object[] values) => format switch
        {
            SecsFormat.ASCII => Item.A((string)values[0]),
            SecsFormat.JIS8 => Item.J((string)values[0]),
            SecsFormat.Boolean => Item.Boolean(values.Cast<bool>().ToArray()),
            SecsFormat.Binary => Item.B(values.Cast<byte>().ToArray()),
            SecsFormat.U1 => Item.U1(values.Cast<byte>().ToArray()),
            SecsFormat.U2 => Item.U2(values.Cast<ushort>().ToArray()),
            SecsFormat.U4 => Item.U4(values.Cast<uint>().ToArray()),
            SecsFormat.U8 => Item.U8(values.Cast<ulong>().ToArray()),
            SecsFormat.I1 => Item.I1(values.Cast<sbyte>().ToArray()),
            SecsFormat.I2 => Item.I2(values.Cast<short>().ToArray()),
            SecsFormat.I4 => Item.I4(values.Cast<int>().ToArray()),
            SecsFormat.I8 => Item.I8(values.Cast<long>().ToArray()),
            SecsFormat.F4 => Item.F4(values.Cast<float>().ToArray()),
            SecsFormat.F8 => Item.F8(values.Cast<double>().ToArray()),
            _ => throw new NotSupportedException($"{format} is not supported")
        };

        /// <returns>False if it does not fit without changing the value</returns>
        private static bool TryConvert(object value, Type type, out object result)
        {
            result = value;
            if (value.GetType() == type) return true;

            try
            {
                result = Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
                // Too large for a float, it would become infinity
                if (result is float x && float.IsInfinity(x) && !double.IsInfinity(Convert.ToDouble(value, CultureInfo.InvariantCulture))) return false;
                // 1.5 to int would be rounded
                return value is string || type == typeof(string) || type == typeof(bool) || type == typeof(float) || type == typeof(double)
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
            object plain = item.Format switch
            {
                SecsFormat.List => value.Items.ToArray(),
                SecsFormat.ASCII or SecsFormat.JIS8 => item.GetString(),
                SecsFormat.Binary => item.GetMemory<byte>().ToArray(),
                SecsFormat.Boolean => item.GetMemory<bool>().ToArray().Cast<object>().ToArray(),
                // Boxed, so U1 is numbers and not base64 like a byte[]
                _ => item.Numbers().ToArray()
            };
            if (plain is object[] { Length: 1 } one && !value.IsArray) plain = one[0];

            writer.WriteStartObject();
            writer.WritePropertyName("format");
            JsonSerializer.Serialize(writer, item.Format, options);
            writer.WritePropertyName("value");
            JsonSerializer.Serialize(writer, plain, options);
            writer.WriteEndObject();
        }

        public override SecsValue Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        {
            var json = JsonElement.ParseValue(ref reader);
            var format = json.GetProperty("format").Deserialize<SecsFormat>(options);
            var value = json.GetProperty("value");

            T[] Elements<T>() => value.ValueKind == JsonValueKind.Array
                // One by one, as T[] a byte[] would be read as base64
                ? value.EnumerateArray().Select(x => x.Deserialize<T>(options)).ToArray()
                : new[] { value.Deserialize<T>(options) };

            var item = format switch
            {
                SecsFormat.List => L(value.Deserialize<SecsValue[]>(options).Select(x => x.Item).ToArray()),
                SecsFormat.ASCII => A(value.GetString()),
                SecsFormat.JIS8 => J(value.GetString()),
                SecsFormat.Binary => B(value.GetBytesFromBase64()),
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
                _ => throw new JsonException($"{format} is not supported")
            };
            // Checked like a value from the host
            return new(item.ToSecsValue().Item, format != SecsFormat.List && value.ValueKind == JsonValueKind.Array);
        }
    }
}
