using Secs4Net;
using SecsGem.NetCore.Helper;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Test.Test
{
    public class ItemHelperTest
    {
        [Test]
        [SetCulture("de-DE")]
        public void Value_As_Text()
        {
            Assert.That(A("x").ToText(), Is.EqualTo("x"));
            Assert.That(A("").ToText(), Is.EqualTo(""));
            Assert.That(F4(1.5f).ToText(), Is.EqualTo("1.5"));
            Assert.That(I4(-1, 2).ToText(), Is.EqualTo("-1 2"));
            Assert.That(Boolean(true).ToText(), Is.EqualTo("True"));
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
            var time = DateTime.Now.ToSecsTime(SecsGem.NetCore.Standard.SecsTimeFormat.Extended);
            Assert.That(time, Has.Length.LessThanOrEqualTo(32));
            Assert.That(DateTime.Parse(time), Is.EqualTo(DateTime.Now).Within(5).Seconds);
        }

        [Test]
        public void Nested_Lists_Are_Limited()
        {
            var item = L();
            Assert.Throws<SecsGem.NetCore.Error.SecsValueException>(() =>
            {
                for (var i = 0; i < 40; i++) item = L(item);
            });
        }
    }
}
