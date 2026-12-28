using Secs4Net;
using SecsGem.NetCore.Helper;
using System.Globalization;

namespace SecsGem.NetCore
{
    /// <summary>
    /// Id of a variable, collection event or report, a number or text. Remembers the format it was created or received with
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
            return item.Format is SecsFormat.ASCII or SecsFormat.JIS8
                ? new(item.GetString(), SecsFormat.ASCII)
                : new(item.ToULong().ToString(CultureInfo.InvariantCulture), item.Format);
        }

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
