using Secs4Net;
using SecsGem.NetCore.Helper;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Test.Test
{
    public class SecsValueTest
    {
        private static readonly object[] Formats =
        {
            new object[] { (SecsValue)"x", SecsFormat.ASCII },
            new object[] { (SecsValue)true, SecsFormat.Boolean },
            new object[] { (SecsValue)(byte)1, SecsFormat.U1 },
            new object[] { (SecsValue)(ushort)1, SecsFormat.U2 },
            new object[] { (SecsValue)1u, SecsFormat.U4 },
            new object[] { (SecsValue)1ul, SecsFormat.U8 },
            new object[] { (SecsValue)(sbyte)-1, SecsFormat.I1 },
            new object[] { (SecsValue)(short)-1, SecsFormat.I2 },
            new object[] { (SecsValue)(-1), SecsFormat.I4 },
            new object[] { (SecsValue)(-1L), SecsFormat.I8 },
            new object[] { (SecsValue)1.5f, SecsFormat.F4 },
            new object[] { (SecsValue)1.5, SecsFormat.F8 },
            new object[] { (SecsValue)new[] { true, false }, SecsFormat.Boolean },
            new object[] { (SecsValue)new byte[] { 1, 2 }, SecsFormat.Binary },
            new object[] { (SecsValue)new ushort[] { 1, 2 }, SecsFormat.U2 },
            new object[] { (SecsValue)new uint[] { 1, 2 }, SecsFormat.U4 },
            new object[] { (SecsValue)new ulong[] { 1, 2 }, SecsFormat.U8 },
            new object[] { (SecsValue)new sbyte[] { 1, 2 }, SecsFormat.I1 },
            new object[] { (SecsValue)new short[] { 1, 2 }, SecsFormat.I2 },
            new object[] { (SecsValue)new[] { 1, 2 }, SecsFormat.I4 },
            new object[] { (SecsValue)new long[] { 1, 2 }, SecsFormat.I8 },
            new object[] { (SecsValue)new float[] { 1, 2 }, SecsFormat.F4 },
            new object[] { (SecsValue)new double[] { 1, 2 }, SecsFormat.F8 },
            new object[] { SecsValue.U1(1, 2), SecsFormat.U1 },
            new object[] { SecsValue.J("x"), SecsFormat.JIS8 },
            new object[] { SecsValue.List("x", 1, SecsValue.List(2u)), SecsFormat.List },
            new object[] { (SecsValue)(SecsId)5u, SecsFormat.U4 },
            new object[] { (SecsValue)(SecsId)"T", SecsFormat.ASCII },
            new object[] { (SecsValue)U2(7), SecsFormat.U2 },
            new object[] { default(SecsValue), SecsFormat.List },
            new object[] { (SecsValue)(string)null, SecsFormat.List },
        };

        [TestCaseSource(nameof(Formats))]
        public void Sent_In_The_Format_Of_Its_Type(SecsValue value, SecsFormat format)
        {
            Assert.That(value.Format, Is.EqualTo(format));
            // The same after the network
            Assert.That(ItemHelper.Decode(value.Item.Encode()).ToSecsValue(), Is.EqualTo(value));
        }

        [Test]
        public void Read_In_Any_Format_It_Fits()
        {
            Assert.That(((SecsValue)U1(5)).ToInt32(), Is.EqualTo(5));
            Assert.That(((SecsValue)5L).ToByte(), Is.EqualTo(5));
            Assert.That(((SecsValue)5).ToDouble(), Is.EqualTo(5.0));
            Assert.That(((SecsValue)2.0).ToInt64(), Is.EqualTo(2L));
            Assert.That(((SecsValue)"42").ToUInt32(), Is.EqualTo(42u));
            Assert.That(((SecsValue)true).ToBoolean(), Is.True);
            Assert.That(((SecsValue)1.5f).ToSingle(), Is.EqualTo(1.5f));
            Assert.That(((SecsValue)ulong.MaxValue).ToUInt64(), Is.EqualTo(ulong.MaxValue));
            Assert.That(((SecsValue)(sbyte)-1).ToSByte(), Is.EqualTo(-1));
            Assert.That(((SecsValue)(short)-1).ToInt16(), Is.EqualTo(-1));
            Assert.That(((SecsValue)(ushort)1).ToUInt16(), Is.EqualTo(1));
            Assert.That(((SecsValue)new uint[] { 1, 2 }).ToArray<int>(), Is.EqualTo(new[] { 1, 2 }));
            Assert.That(SecsValue.List(1, "x").Items, Is.EqualTo(new SecsValue[] { 1, "x" }));
        }

        [Test]
        public void Read_Throws_If_It_Does_Not_Fit()
        {
            Assert.Throws<InvalidCastException>(() => ((SecsValue)1.5).ToInt32(), "rounded");
            Assert.Throws<InvalidCastException>(() => ((SecsValue)300).ToByte(), "too large");
            Assert.Throws<InvalidCastException>(() => ((SecsValue)(-1)).ToUInt32(), "negative");
            Assert.Throws<InvalidCastException>(() => ((SecsValue)"many").ToInt32(), "not a number");
            Assert.Throws<InvalidCastException>(() => ((SecsValue)new[] { 1, 2 }).ToInt32(), "two elements");
            Assert.Throws<InvalidCastException>(() => default(SecsValue).ToInt32(), "unknown");
            Assert.Throws<InvalidCastException>(() => SecsValue.List(1).ToArray<int>(), "list");
            Assert.Throws<InvalidCastException>(() => _ = ((SecsValue)1).Items, "not a list");
        }

        [Test]
        [SetCulture("de-DE")]
        public void Text_Never_Throws()
        {
            Assert.That(((SecsValue)"LOT").ToText(), Is.EqualTo("LOT"));
            Assert.That(((SecsValue)1.5).ToText(), Is.EqualTo("1.5"));
            Assert.That(((SecsValue)new[] { 1, 2 }).ToText(), Is.EqualTo("1 2"));
            Assert.That(default(SecsValue).ToText(), Is.Null);
            Assert.That(SecsValue.List("x").ToText(), Is.Null);
            Assert.That(SecsValue.List("x").ToString(), Is.EqualTo("L[1]"));
            Assert.That(((SecsValue)1.5).ToString(), Is.EqualTo("1.5"));
        }

        [Test]
        public void Equal_Only_In_The_Same_Format()
        {
            SecsValue five = 5, nan = double.NaN;
            Assert.That(five, Is.EqualTo((SecsValue)(1 + 4)));
            Assert.That(five, Is.Not.EqualTo((SecsValue)5u));
            Assert.That(nan, Is.EqualTo((SecsValue)(0.0 / 0.0)));
            Assert.That((SecsValue)new uint[] { 5 }, Is.EqualTo((SecsValue)5u), "the same on the wire");
            Assert.That(default(SecsValue) == SecsValue.List(), Is.True);
        }

        private static readonly object[] Conversions =
        {
            // value, current, result or null if refused
            new object[] { (SecsValue)60L, (SecsValue)1, (SecsValue)60 },
            new object[] { (SecsValue)"1.25", (SecsValue)0.5, (SecsValue)1.25 },
            new object[] { (SecsValue)5, (SecsValue)"A", (SecsValue)"5" },
            new object[] { (SecsValue)(byte)1, (SecsValue)true, (SecsValue)true },
            new object[] { (SecsValue)new uint[] { 3, 4 }, (SecsValue)new[] { 1, 2 }, (SecsValue)new[] { 3, 4 } },
            new object[] { (SecsValue)5, (SecsValue)new[] { 1, 2 }, (SecsValue)new[] { 5 } },
            new object[] { SecsValue.List(1), SecsValue.List("x"), SecsValue.List(1) },
            new object[] { (SecsValue)7, default(SecsValue), (SecsValue)7 },
            new object[] { (SecsValue)60.5, (SecsValue)1, null },
            new object[] { (SecsValue)"many", (SecsValue)1, null },
            new object[] { (SecsValue)new[] { 1, 2 }, (SecsValue)1, null },
            new object[] { (SecsValue)new[] { 1, 2 }, (SecsValue)"A", null },
            new object[] { default(SecsValue), (SecsValue)1, null },
            new object[] { SecsValue.List(1), (SecsValue)1, null },
            new object[] { (SecsValue)1, SecsValue.List(1), null },
            new object[] { (SecsValue)1e300, (SecsValue)1.5f, null },
        };

        [TestCaseSource(nameof(Conversions))]
        public void Host_Value_Takes_The_Format_Of_The_Constant(SecsValue value, SecsValue current, SecsValue? expected)
        {
            var ok = value.TryConvertTo(current, out var result);
            Assert.That(ok, Is.EqualTo(expected != null));
            if (ok)
            {
                Assert.That(result, Is.EqualTo(expected.Value));
                Assert.That(result.IsArray, Is.EqualTo(current.IsArray));
            }
        }

        [Test]
        public void Limits_Need_A_Number()
        {
            Assert.That(((SecsValue)5).IsInRange(0, 10), Is.True);
            Assert.That(((SecsValue)"5").IsInRange(0, 10), Is.True);
            Assert.That(((SecsValue)new[] { 1, 9 }).IsInRange(0, 10), Is.True);
            Assert.That(((SecsValue)new[] { 1, 11 }).IsInRange(0, 10), Is.False);
            Assert.That(((SecsValue)11).IsInRange(default, 10), Is.False);
            Assert.That(((SecsValue)(-1)).IsInRange(0, default), Is.False);
            Assert.That(((SecsValue)double.NaN).IsInRange(0, 10), Is.False);
            Assert.That(((SecsValue)true).IsInRange(0, 10), Is.False);
            Assert.That(SecsValue.List(1).IsInRange(0, 10), Is.False);
            Assert.That(SecsValue.List(1).IsInRange(default, default), Is.True);
        }
    }
}
