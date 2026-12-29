using Secs4Net;
using SecsGem.NetCore.Helper;
using System.Globalization;

namespace SecsGem.NetCore
{
    /// <summary>
    /// Id of a variable, collection event, report or alarm, a number or text. Remembers the format it was created or received with
    /// for sending, but the same id in another format is equal: U2 300, U4 300 and "300".
    /// Prefer numbers, SECS-II allows text but GEM hosts may not accept it.
    /// </summary>
    public readonly struct SecsId : IEquatable<SecsId>
    {
        private readonly string _text;

        private readonly SecsFormat _format;

        private SecsId(string text, SecsFormat format)
        {
            if (string.IsNullOrEmpty(text)) throw new ArgumentException("Id is empty", nameof(text));
            _text = text;
            _format = format;
        }

        /// <summary>
        /// If no id was assigned
        /// </summary>
        public bool IsEmpty => _text == null;

        public static implicit operator SecsId(uint id) => new(id.ToString(CultureInfo.InvariantCulture), SecsFormat.U4);

        public static implicit operator SecsId(string id) => new(id, SecsFormat.ASCII);

        public static bool operator ==(SecsId left, SecsId right) => left.Equals(right);

        public static bool operator !=(SecsId left, SecsId right) => !left.Equals(right);

        internal static SecsId From(Item item)
        {
            var format = (SecsFormat)(int)item.Format;
            return format is SecsFormat.ASCII or SecsFormat.JIS8
                ? new(item.GetString(), SecsFormat.ASCII)
                : new(item.ToULongs().Single().ToString(CultureInfo.InvariantCulture), format);
        }

        /// <summary>
        /// Ids of S5F5 as an array, as a flat list or as a single text
        /// </summary>
        internal static List<SecsId> FromMany(Item item)
        {
            var format = (SecsFormat)(int)item.Format;
            if (format == SecsFormat.List) return item.Items.Select(From).ToList();
            if (item.Count == 0) return new();
            if (format is SecsFormat.ASCII or SecsFormat.JIS8) return new() { From(item) };
            return item.ToULongs().Select(x => new SecsId(x.ToString(CultureInfo.InvariantCulture), format)).ToList();
        }

        /// <summary>
        /// Ids of S5F5, numbers as an array and a list if there is text since that has no array
        /// </summary>
        internal static Item ToItem(IEnumerable<SecsId> ids)
        {
            var items = ids.Select(x => x.ToItem()).ToArray();
            if (items.Any(x => x.Format == Secs4Net.SecsFormat.ASCII)) return Item.L(items);

            var numbers = items.Select(x => x.ToULongs().Single()).ToArray();
            return numbers.All(x => x <= uint.MaxValue) ? Item.U4(numbers.Select(x => (uint)x).ToArray()) : Item.U8(numbers);
        }

        internal SecsValue ToValue() => new(ToItem());

        internal Item ToItem()
        {
            if (IsEmpty) throw new InvalidOperationException("Id is not set");
            if (_format == SecsFormat.ASCII) return Item.A(_text);

            var number = ulong.Parse(_text, CultureInfo.InvariantCulture);
            return _format switch
            {
                SecsFormat.U1 => Item.U1((byte)number),
                SecsFormat.U2 => Item.U2((ushort)number),
                SecsFormat.U4 => Item.U4((uint)number),
                SecsFormat.U8 => Item.U8(number),
                SecsFormat.I1 => Item.I1((sbyte)number),
                SecsFormat.I2 => Item.I2((short)number),
                SecsFormat.I4 => Item.I4((int)number),
                SecsFormat.I8 => Item.I8((long)number),
                _ => throw new InvalidOperationException($"{_format} is not an id format")
            };
        }

        public bool Equals(SecsId other) => _text == other._text;

        public override bool Equals(object obj) => obj is SecsId other && Equals(other);

        public override int GetHashCode() => _text?.GetHashCode() ?? 0;

        public override string ToString() => _text ?? "";
    }
}
