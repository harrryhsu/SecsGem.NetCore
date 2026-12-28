using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State.Client;
using SecsGem.NetCore.Test.Helper;
using System.Net;
using System.Net.Sockets;

namespace SecsGem.NetCore.Test.Test
{
    /// <summary>
    /// What the host gets if the code of the equipment is missing or fails
    /// </summary>
    public class HandlerTest : SecsGemTestBase
    {
        private sealed class Empty : ISecsGemEquipment
        { }

        private readonly EquipmentConstant _speed = new() { Id = 2, Value = 50 };

        public override async Task Setup()
        {
            await base.Setup();
            _speed.Value = 50;
            _server.Feature.Commands.Add(new Command { Name = "START" });
            _server.Feature.Terminals.Add(new Terminal { Id = 1 });
            _server.Feature.EquipmentConstants.Add(_speed);
            _server.Feature.StatusVariables.Add(new StatusVariable { Id = 1, Value = "old" });
            _server.Feature.StatusVariables.Add(new StatusVariable { Id = 5, Standard = GemVariable.ControlState });
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task What_Is_Not_Implemented_Is_Refused(bool set)
        {
            if (set) _server.Equipment = new Empty();
            Assert.That(await _client.Function.S2F41HostCommandSend("START", new()), Is.EqualTo(SECS_RESPONSE.HCACK.CannotDoNow));
            Assert.That(await _client.Function.S10F3TerminalDisplaySingle(1, "x"), Is.EqualTo(SECS_RESPONSE.ACKC10.WillNotBeDisplayed));
            Assert.That(await _client.Function.S2F31DateAndTimeSetRequest(DateTime.Now), Is.False);
            // The library can do these by itself
            Assert.That(await _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = 2, Value = 60 } }), Is.EqualTo(SECS_RESPONSE.EAC.Ok));
            Assert.That((await _client.Function.S1F3SelectedEquipmentStatusRequest(new SecsId[] { 1 }))[1], Is.EqualTo("old"));
            Assert.That(await _server.Function.S10F1TerminalRequest(1, "x"), Is.EqualTo(SECS_RESPONSE.ACKC10.WillNotBeDisplayed));
        }

        [Test]
        public async Task Failed_Read_Is_Sent_Empty()
        {
            var fail = true;
            var errors = new List<SecsGemException>();
            _server.Equipment = new FakeEquipment
            {
                OnRead = _ =>
                {
                    if (fail) throw new Exception("PLC not reachable");
                },
                OnError = errors.Add
            };

            async Task<string[]> Read()
            {
                var reply = await _client.Function.Send(new SecsMessage(1, 3) { SecsItem = Item.L(Item.U4(1), Item.U4(5)) });
                return reply.SecsItem.Items.Select(x => x.Format == SecsFormat.List ? "empty" : x.Format == SecsFormat.ASCII ? x.GetString() : x.FirstValue<byte>().ToString()).ToArray();
            }

            // What the library knows is still right
            Assert.That(await Read(), Is.EqualTo(new[] { "empty", "5" }));
            Assert.That(errors.Single().InnerException.Message, Is.EqualTo("PLC not reachable"));
            fail = false;
            Assert.That(await Read(), Is.EqualTo(new[] { "old", "5" }));
        }

        [Test]
        public async Task Crash_In_Unknown_Message_Is_Answered()
        {
            _server.Equipment = new FakeEquipment { OnUnknown = _ => throw new Exception("Bug") };
            var ex = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _client.Function.Send(new SecsMessage(11, 1)));
            Assert.That((HsmsErrorCode)ex.SecsMessage.F, Is.EqualTo(HsmsErrorCode.UnrecognizedStream));
        }

        [Test]
        public async Task Crash_In_Error_Does_Not_Stop_Listening()
        {
            var busy = new TcpListener(IPAddress.Loopback, 0) { ExclusiveAddressUse = true };
            busy.Start();
            var errors = 0;
            _server.Equipment = new FakeEquipment
            {
                OnError = _ =>
                {
                    errors++;
                    throw new Exception("Log full");
                }
            };
            _server._option.Target = (IPEndPoint)busy.LocalEndpoint;
            await _client.DisposeAsync();
            for (var i = 0; i < 50 && errors == 0; i++) await Task.Delay(50);
            Assert.That(errors, Is.GreaterThan(0));
            busy.Stop();

            _client = new(new SecsGemOption { Target = _server._option.Target, ActiveConnect = true });
            for (var i = 0; ; i++)
            {
                try
                {
                    await _client.ConnectAsync();
                    break;
                }
                catch (SecsGemConnectionException) when (i < 20)
                {
                    await Task.Delay(200);
                }
            }
            await _client.State.WaitForState(GemClientStateModel.ControlOffLine, 3000);
        }
    }
}
