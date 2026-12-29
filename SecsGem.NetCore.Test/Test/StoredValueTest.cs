using Secs4Net;
using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Storage;
using System.Text.Json;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Test.Test
{
    /// <summary>
    /// Host settings are stored as JSON, every format has to come back exactly as it was
    /// </summary>
    public class StoredValueTest
    {
        private static readonly JsonSerializerOptions Json = ServerSettings.Json;

        private static readonly Item[] Items =
        {
            L(),
            L(U4(1), L(A("x"), L()), Item.Boolean(true)),
            A("text"),
            A(""),
            A("quote \" and \\ and \n"),
            J("jis"),
            B(Array.Empty<byte>()),
            B(new byte[] { 7 }),
            B(new byte[] { 0, 1, 255 }),
            Item.Boolean(Array.Empty<bool>()),
            Item.Boolean(new[] { false }),
            Item.Boolean(new[] { true, false }),
            U1(Array.Empty<byte>()),
            U1(new byte[] { 0, 255 }),
            U2(new ushort[] { ushort.MaxValue }),
            U2(new ushort[] { 0, ushort.MaxValue }),
            U4(Array.Empty<uint>()),
            U4(new uint[] { 900001 }),
            U4(new uint[] { 0, uint.MaxValue }),
            U8(new ulong[] { ulong.MaxValue }),
            U8(new ulong[] { 0, ulong.MaxValue }),
            I1(new sbyte[] { sbyte.MinValue }),
            I1(new sbyte[] { sbyte.MinValue, sbyte.MaxValue }),
            I2(new short[] { short.MinValue, short.MaxValue }),
            I4(Array.Empty<int>()),
            I4(new[] { -1 }),
            I4(new[] { int.MinValue, int.MaxValue }),
            I8(new[] { long.MinValue, long.MaxValue }),
            F4(new[] { 1.5f }),
            F4(new[] { float.MinValue, float.MaxValue, float.Epsilon, 0.1f, float.NaN, float.PositiveInfinity, float.NegativeInfinity }),
            F8(Array.Empty<double>()),
            F8(new[] { 0.1 }),
            F8(new[] { double.MinValue, double.MaxValue, double.Epsilon, -0.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity }),
        };

        [Test]
        public void Every_Format_Is_Covered()
        {
            var covered = Items.SelectMany(Flatten).Select(x => x.Format).ToHashSet();
            Assert.That(covered, Is.EquivalentTo(System.Enum.GetValues<SecsFormat>()));

            static IEnumerable<Item> Flatten(Item x) => x.Format == SecsFormat.List ? x.Items.SelectMany(Flatten).Prepend(x) : new[] { x };
        }

        [TestCaseSource(nameof(Items))]
        public void Item_Comes_Back_The_Same(Item item)
        {
            var back = RoundTrip(StoredValue.From(item)).ToItem();
            // The encoded bytes compare format, count and every bit of the values, NaN included
            Assert.That(back.Encode(), Is.EqualTo(item.Encode()), ToJson(item));
        }

        [Test]
        public void Json_Is_Readable()
        {
            Assert.That(ToJson(U4(5)), Is.EqualTo("""{"format":"U4","value":5}"""));
            Assert.That(ToJson(U4(1, 2)), Is.EqualTo("""{"format":"U4","value":[1,2]}"""));
            Assert.That(ToJson(U4(Array.Empty<uint>())), Is.EqualTo("""{"format":"U4","value":[]}"""));
            Assert.That(ToJson(U1(1, 2)), Is.EqualTo("""{"format":"U1","value":[1,2]}"""));
            Assert.That(ToJson(A("x")), Is.EqualTo("""{"format":"ASCII","value":"x"}"""));
            Assert.That(ToJson(B(new byte[] { 0, 1, 2 })), Is.EqualTo("""{"format":"Binary","value":"AAEC"}"""));
            Assert.That(ToJson(F8(1.5)), Is.EqualTo("""{"format":"F8","value":1.5}"""));
            Assert.That(ToJson(F4(float.NaN)), Is.EqualTo("""{"format":"F4","value":"NaN"}"""));
            Assert.That(ToJson(L(Item.Boolean(true), L())), Is.EqualTo("""{"format":"List","value":[{"format":"Boolean","value":true},{"format":"List","value":[]}]}"""));
        }

        private static readonly object[] Values =
        {
            "text", true, (byte)1, (ushort)2, 3u, 4ul, (sbyte)-1, (short)-2, -3, -4L, 1.5f, 2.5,
            new[] { true, false }, new byte[] { 1, 2 }, new ushort[] { 1, 2 }, new uint[] { 1, 2 }, new ulong[] { 1, 2 },
            new sbyte[] { -1, 2 }, new short[] { -1, 2 }, new[] { -1, 2 }, new[] { -1L, 2 }, new[] { 1.5f, 2 }, new[] { 1.5, 2 },
            new object[] { 1u, "x", new object[] { true } },
        };

        [TestCaseSource(nameof(Values))]
        public void Constant_Value_Comes_Back_With_Its_Type(object value)
        {
            var back = RoundTrip(StoredValue.From(value)).ToValue();
            Assert.That(back, Is.EqualTo(value));
            Assert.That(back.GetType(), Is.EqualTo(value.GetType()));
        }

        [Test]
        public void Constant_Value_Is_Read_Like_A_Value_From_The_Host()
        {
            // One element is read as itself and null as an empty list, ServerSettings puts it back into the type of the constant
            Assert.That(RoundTrip(StoredValue.From(new uint[] { 7 })).ToValue(), Is.EqualTo(7u));
            Assert.That(RoundTrip(StoredValue.From(null)).ToValue(), Is.Null);
            Assert.That(RoundTrip(StoredValue.From(new object[0])).ToValue(), Is.Null);
        }

        [Test]
        public void Deepest_Value_The_Host_Can_Set_Is_Stored()
        {
            var item = U4(1);
            for (var i = 0; i < ItemHelper.MaxDepth; i++) item = L(item);
            var value = item.ToValue();
            Assert.That(() => L(item).ToValue(), Throws.InstanceOf<FormatException>(), "one more is refused");

            var back = RoundTrip(new List<StoredConstant> { new(StoredValue.From(1u), StoredValue.From(value)) });
            Assert.That(back.Single().Value.ToValue(), Is.EqualTo(value));
        }

        private static readonly Item[] Ids =
        {
            U1(1), U2(300), U4(900001), U8(ulong.MaxValue), I1(1), I2(300), I4(900001), I8(long.MaxValue), A("temp"),
        };

        [TestCaseSource(nameof(Ids))]
        public void Id_Keeps_Its_Format(Item item)
        {
            var back = RoundTrip(StoredValue.From(item.ToId())).ToId();
            Assert.That(back.ToItem().Encode(), Is.EqualTo(item.Encode()));
        }

        [TestCase("""{"format":"Nope","value":1}""")]
        [TestCase("""{"format":8,"value":"AA=="}""")]
        [TestCase("""{"format":"U1","value":300}""")]
        [TestCase("""{"format":"U4","value":"1"}""")]
        [TestCase("""{"format":"U4","value":[1,"2"]}""")]
        [TestCase("""{"format":"ASCII","value":1}""")]
        [TestCase("""{"format":"List","value":{"format":"U4","value":1}}""")]
        [TestCase("""{"format":"List","value":[1]}""")]
        [TestCase("""[1]""")]
        public void Damaged_Json_Throws(string json)
        {
            Assert.That(() => FromJson(json), Throws.InstanceOf<JsonException>().Or.InstanceOf<FormatException>().Or.InstanceOf<InvalidOperationException>());
        }

        private static T RoundTrip<T>(T value) => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, Json), Json);

        private static string ToJson(Item item) => JsonSerializer.Serialize(StoredValue.From(item), Json);

        private static Item FromJson(string json) => JsonSerializer.Deserialize<StoredValue>(json, Json).ToItem();
    }
}
