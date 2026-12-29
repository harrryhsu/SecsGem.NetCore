using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Helper;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Test.Test
{
    public class SecsIdTest
    {
        private static readonly SecsValue[] _received = { U1(30), U2(300), U4(300), U8(ulong.MaxValue), I1(30), I2(300), I4(300), I8(300), A("LOT"), A("300") };

        [TestCaseSource(nameof(_received))]
        public void Sent_Back_As_Received(SecsValue item)
        {
            var sent = item.ToId().ToValue();
            Assert.That(sent.Format, Is.EqualTo(item.Format));
            Assert.That(sent.ToText(), Is.EqualTo(item.ToText()));
        }

        [Test]
        public void Created_As_Number_Or_Text()
        {
            Assert.That(((SecsId)300).ToValue().Format, Is.EqualTo(SecsFormat.U4));
            Assert.That(((SecsId)"300").ToValue().Format, Is.EqualTo(SecsFormat.ASCII));
        }

        [Test]
        public void Equal_In_Any_Format()
        {
            var ids = new SecsId[] { 300, "300", U2(300).ToId(), I8(300).ToId() };
            Assert.That(ids.Distinct().Count(), Is.EqualTo(1));
            Assert.That((SecsId)300 == "300" && (SecsId)300 != 301 && (SecsId)"lot" != "LOT" && (SecsId)"0300" != 300);
        }

        [Test]
        public void Invalid()
        {
            Assert.Throws<ArgumentException>(() => _ = (SecsId)"");
            Assert.Throws<ArgumentException>(() => _ = (SecsId)(string)null);
            Assert.Throws<SecsValueException>(() => A("").ToId());
            Assert.Throws<InvalidOperationException>(() => default(SecsId).ToValue());
            foreach (var item in new[] { I4(-1), U4(1, 2), U4(), L(U4(1)), F8(1), B(1), Boolean(true) })
            {
                Assert.That(() => item.ToId(), Throws.Exception, item.ToString());
            }
        }

        [Test]
        public void Many_As_Array_List_Or_Text()
        {
            var ids = new SecsId[] { 1, 300 };
            foreach (var item in new[] { U2(1, 300), I8(1, 300), L(U1(1), U2(300)), SecsValue.FromIds(ids) }) Assert.That(item.ToIds(), Is.EqualTo(ids));
            foreach (var item in new[] { U4(), L(), A("") }) Assert.That(item.ToIds(), Is.Empty);
            Assert.That(A("HOT").ToIds(), Is.EqualTo(new SecsId[] { "HOT" }));

            Assert.That(SecsValue.FromIds(ids).Format, Is.EqualTo(SecsFormat.U4));
            Assert.That(SecsValue.FromIds(Array.Empty<SecsId>()).Format, Is.EqualTo(SecsFormat.U4));
            Assert.That(SecsValue.FromIds(new[] { U8(ulong.MaxValue).ToId() }).Format, Is.EqualTo(SecsFormat.U8));
            Assert.That(SecsValue.FromIds(new SecsId[] { "HOT", 1 }).ToIds(), Is.EqualTo(new SecsId[] { "HOT", 1 }));

            Assert.That(() => L(L(U4(1))).ToIds(), Throws.Exception);
            Assert.That(() => I4(1, -1).ToIds(), Throws.Exception);
        }

        [Test]
        public void Variables_Share_Ids()
        {
            var f = new SecsGemServerFeature();
            f.StatusVariables.Add(new StatusVariable { Id = 1 });
            var ex = Assert.Throws<ArgumentException>(() => f.EquipmentConstants.Add(new EquipmentConstant { Id = 1 }));
            Assert.That(ex.Message, Is.EqualTo("EquipmentConstant id 1 is already used by a StatusVariable"));
            Assert.Throws<ArgumentException>(() => f.DataVariables.Add(new DataVariable { Id = "1" }));
            Assert.Throws<ArgumentException>(() => f.StatusVariables.Add(new StatusVariable { Id = 1 }));
            Assert.Throws<ArgumentException>(() => f.StatusVariables.Add(new StatusVariable()));
            Assert.That(f.StatusVariables.Count + f.EquipmentConstants.Count + f.DataVariables.Count, Is.EqualTo(1));

            // The others only have to be unique in their own list
            f.Alarms.Add(new Alarm { Id = 1 });
            f.CollectionEvents.Add(new CollectionEvent { Id = 1 });
            f.CollectionReports.Add(new CollectionReport { Id = 1 });
            Assert.Throws<ArgumentException>(() => f.Alarms.Add(new Alarm { Id = 1 }));
            Assert.Throws<ArgumentException>(() => f.CollectionEvents.Add(new CollectionEvent { Id = 1 }));
            Assert.Throws<ArgumentException>(() => f.CollectionReports.Add(new CollectionReport { Id = 1 }));
        }

        [Test]
        public void Removed_Ids_Are_Free_Again()
        {
            var f = new SecsGemServerFeature();
            var sv = new StatusVariable { Id = 1 };
            f.StatusVariables.Add(sv);
            f.StatusVariables.Remove(sv);
            f.DataVariables.AddRange(new DataVariable[] { new() { Id = 1 }, new() { Id = 2 } });

            f.DataVariables[0] = new DataVariable { Id = 1 };
            Assert.Throws<ArgumentException>(() => f.DataVariables[0] = new DataVariable { Id = 2 });
            Assert.Throws<ArgumentException>(() => f.StatusVariables.Add(sv));
            f.DataVariables[0] = new DataVariable { Id = 3 };
            f.StatusVariables.Add(sv);

            f.DataVariables.Clear();
            Assert.Throws<ArgumentException>(() => f.EquipmentConstants.Add(new EquipmentConstant { Id = 1 }));
            f.EquipmentConstants.AddRange(new EquipmentConstant[] { new() { Id = 2 }, new() { Id = 3 } });
        }
    }
}
