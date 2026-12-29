using SecsGem.NetCore.Error;
using Secs4Net;
using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Storage;
using System.Text.Json;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Test.Test
{
    /// <summary>
    /// Host settings are stored as JSON, every format has to come back exactly as it was
    /// </summary>
    public class SecsValueJsonTest
    {
        private static readonly JsonSerializerOptions Json = ServerSettings.Json;

        private static readonly SecsValue[] Items =
        {
            L(),
            L(U4(1), L(A("x"), L()), Boolean(true)),
            A("text"),
            A(""),
            A("quote \" and \\ and \n"),
            J("jis"),
            B(Array.Empty<byte>()),
            B(new byte[] { 7 }),
            B(new byte[] { 0, 1, 255 }),
            Boolean(Array.Empty<bool>()),
            Boolean(new[] { false }),
            Boolean(new[] { true, false }),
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

            static IEnumerable<SecsValue> Flatten(SecsValue x) => x.Format == SecsFormat.List ? x.Items.SelectMany(Flatten).Prepend(x) : new[] { x };
        }

        [TestCaseSource(nameof(Items))]
        public void Item_Comes_Back_The_Same(SecsValue item)
        {
            var back = RoundTrip((SecsValue)item).Item;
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
            Assert.That(ToJson(L(Boolean(true), L())), Is.EqualTo("""{"format":"List","value":[{"format":"Boolean","value":true},{"format":"List","value":[]}]}"""));
        }

        [Test]
        public void Array_Of_One_Stays_An_Array()
        {
            // SECS-II sends both the same way, an equipment constant needs to know
            var single = RoundTrip((SecsValue)7u);
            var array = RoundTrip((SecsValue)new uint[] { 7 });
            Assert.That(single.IsArray, Is.False);
            Assert.That(array.IsArray, Is.True);
            Assert.That(array, Is.EqualTo(single));
            Assert.That(ToJson(new uint[] { 7 }), Is.EqualTo("""{"format":"U4","value":[7]}"""));
            Assert.That(RoundTrip(default(SecsValue)).IsEmpty, Is.True);
        }

        [Test]
        public void Deepest_Value_The_Host_Can_Set_Is_Stored()
        {
            var item = U4(1);
            for (var i = 0; i < ItemHelper.MaxDepth; i++) item = L(item);
            var value = item;
            Assert.That(() => L(item), Throws.InstanceOf<SecsValueException>(), "one more is refused");

            var back = RoundTrip(new List<StoredConstant> { new(1u, value) });
            Assert.That(back.Single().Value, Is.EqualTo(value));
        }

        private static readonly SecsValue[] Ids =
        {
            U1(1), U2(300), U4(900001), U8(ulong.MaxValue), I1(1), I2(300), I4(900001), I8(long.MaxValue), A("temp"),
        };

        [TestCaseSource(nameof(Ids))]
        public void Id_Keeps_Its_Format(SecsValue item)
        {
            var back = RoundTrip((SecsValue)item.ToId()).ToId();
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

        private static string ToJson(SecsValue value) => JsonSerializer.Serialize(value, Json);

        private static Item FromJson(string json) => JsonSerializer.Deserialize<SecsValue>(json, Json).Item;
    }
}
