using Secs4Net;
using SecsGem.NetCore.Helper;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Test.Test
{
    public class ItemHelperTest
    {
        private static readonly Item[] Integers = { U1(7), U2(7), U4(7), U8(7), I1(7), I2(7), I4(7), I8(7) };

        [TestCaseSource(nameof(Integers))]
        public void Id_In_Any_Integer_Format(Item item)
        {
            Assert.That(item.ToUInt(), Is.EqualTo(7));
            Assert.That(item.ToText(), Is.EqualTo("7"));
        }

        [Test]
        public void Invalid_Id_Throws_Instead_Of_Being_Cut()
        {
            Assert.Throws<OverflowException>(() => I4(-1).ToUInt());
            Assert.Throws<OverflowException>(() => U8(uint.MaxValue + 1UL).ToUInt());
            Assert.Throws<NotSupportedException>(() => A("7").ToUInt());
            Assert.Throws<InvalidOperationException>(() => U4().ToUInt());
        }

        [Test]
        public void Ids_As_Array_Or_List()
        {
            Assert.That(U2(1, 300).ToUInts(), Is.EqualTo(new uint[] { 1, 300 }));
            Assert.That(L(U1(1), U2(300)).ToUInts(), Is.EqualTo(new uint[] { 1, 300 }));
            Assert.That(U4().ToUInts(), Is.Empty);
            Assert.That(L().ToUInts(), Is.Empty);
        }

        [Test]
        [SetCulture("de-DE")]
        public void Value_As_Text()
        {
            Assert.That(A("x").ToText(), Is.EqualTo("x"));
            Assert.That(A("").ToText(), Is.EqualTo(""));
            Assert.That(F4(1.5f).ToText(), Is.EqualTo("1.5"));
            Assert.That(I4(-1, 2).ToText(), Is.EqualTo("-1 2"));
            Assert.That(Item.Boolean(true).ToText(), Is.EqualTo("True"));
            Assert.That(L().ToText(), Is.Null);
        }

        [Test]
        public void Body_As_Text_Or_Binary()
        {
            Assert.That(A("AB").ToBytes(), Is.EqualTo(new byte[] { 65, 66 }));
            Assert.That(B(65, 66).ToBytes(), Is.EqualTo(new byte[] { 65, 66 }));
        }

        [Test]
        public void Time_Fits_In_32_Characters()
        {
            var time = DateTime.Now.ToSecsTime();
            Assert.That(time, Has.Length.LessThanOrEqualTo(32));
            Assert.That(DateTime.Parse(time), Is.EqualTo(DateTime.Now).Within(5).Seconds);
        }

        private static readonly object[] Values =
        {
            new object[] { "x", SecsFormat.ASCII },
            new object[] { true, SecsFormat.Boolean },
            new object[] { (byte)1, SecsFormat.U1 },
            new object[] { (ushort)1, SecsFormat.U2 },
            new object[] { 1u, SecsFormat.U4 },
            new object[] { 1ul, SecsFormat.U8 },
            new object[] { (sbyte)-1, SecsFormat.I1 },
            new object[] { (short)-1, SecsFormat.I2 },
            new object[] { -1, SecsFormat.I4 },
            new object[] { -1L, SecsFormat.I8 },
            new object[] { 1.5f, SecsFormat.F4 },
            new object[] { 1.5, SecsFormat.F8 },
            new object[] { new bool[] { true, false }, SecsFormat.Boolean },
            new object[] { new byte[] { 1, 2 }, SecsFormat.Binary },
            new object[] { new ushort[] { 1, 2 }, SecsFormat.U2 },
            new object[] { new uint[] { 1, 2 }, SecsFormat.U4 },
            new object[] { new ulong[] { 1, 2 }, SecsFormat.U8 },
            new object[] { new sbyte[] { 1, 2 }, SecsFormat.I1 },
            new object[] { new short[] { 1, 2 }, SecsFormat.I2 },
            new object[] { new int[] { 1, 2 }, SecsFormat.I4 },
            new object[] { new long[] { 1, 2 }, SecsFormat.I8 },
            new object[] { new float[] { 1, 2 }, SecsFormat.F4 },
            new object[] { new double[] { 1, 2 }, SecsFormat.F8 },
            new object[] { new object[] { "x", 1, new object[] { 2u, "y" } }, SecsFormat.List },
            new object[] { null, SecsFormat.List },
        };

        [TestCaseSource(nameof(Values))]
        public void Value_Round_Trip(object value, SecsFormat format)
        {
            var item = value.ToItem();
            Assert.That(item.Format, Is.EqualTo(format));
            Assert.That(item.ToValue(), Is.EqualTo(value));
            Assert.That(item.ToValue()?.GetType(), Is.EqualTo(value?.GetType()));
        }

        [Test]
        public void Other_Values()
        {
            Assert.That(U4(5).ToItem().Format, Is.EqualTo(SecsFormat.U4));
            Assert.That(1.5m.ToItem().GetString(), Is.EqualTo("1.5"));
            Assert.That(new List<int> { 1, 2 }.ToItem().Count, Is.EqualTo(2));
        }

        [Test]
        public void Nested_Lists_Are_Limited()
        {
            Assert.Throws<NotSupportedException>(() => L(L(U4(1))).ToUInts());
            var item = L();
            for (var i = 0; i < 40; i++) item = L(item);
            Assert.Throws<FormatException>(() => item.ToValue());
        }

        [TestCase("LOT", SecsFormat.ASCII)]
        [TestCase("1000", SecsFormat.U4)]
        [TestCase("0100", SecsFormat.ASCII)]
        [TestCase("-1", SecsFormat.ASCII)]
        [TestCase("99999999999", SecsFormat.ASCII)]
        public void Variable_Id(string id, SecsFormat format)
        {
            Assert.That(id.ToVid().Format, Is.EqualTo(format));
            Assert.That(id.ToVid().ToText(), Is.EqualTo(id));
        }
    }
}
