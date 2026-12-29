using static SecsGem.NetCore.SecsValue;
using Secs4Net;
using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Handler.Server;
using SecsGem.NetCore.Test.Helper;

namespace SecsGem.NetCore.Test.Test
{
    public class InvalidMessageHandlingTest : SecsGemTestBase
    {
        [Test]
        public async Task Handler_Does_Not_Reply()
        {
            _server.Handler.Register<SecsGemServerHandlerTest1>();

            var exception = await AssertEx.ThrowAsync<SecsGemTransactionException>(async () =>
            {
                await _client.Function.S10F3TerminalDisplaySingle(1, "Test");
            });

            Assert.That((HsmsErrorCode)exception.SecsMessage.F, Is.EqualTo(HsmsErrorCode.IllegalData));
        }

        [Test]
        public async Task Handler_Throw()
        {
            _server.Handler.Register<SecsGemServerHandlerTest2>();

            var exception = await AssertEx.ThrowAsync<SecsGemTransactionException>(async () =>
            {
                await _client.Function.S10F3TerminalDisplaySingle(1, "Test");
            });

            Assert.That((HsmsErrorCode)exception.SecsMessage.F, Is.EqualTo(HsmsErrorCode.IllegalData));
        }

        [Test]
        public async Task Orphan_Message()
        {
            Equipment.Target = new FakeEquipment
            {
                OnUnknown = x => x.S == 11 ? new SecsMessage(11, 2, false) { Body = B((byte)(x.Root.ToByte() + 1)) } : null
            };

            var message = await _client.Function.Send(new SecsMessage(11, 1) { Body = B(1) });

            byte ret = 0;
            Assert.DoesNotThrow(() =>
            {
                ret = message.Root.ToByte();
            });

            Assert.That(ret, Is.EqualTo(2));
        }
    }

    [SecsGemStream(10, 3)]
    [SecsGemFunctionType(SecsGemFunctionType.Communication)]
    public class SecsGemServerHandlerTest1 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
        }
    }

    [SecsGemStream(10, 3)]
    [SecsGemFunctionType(SecsGemFunctionType.Communication)]
    public class SecsGemServerHandlerTest2 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            throw new Exception("Test");
        }
    }
}