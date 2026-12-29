using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Client;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Handler.Server;
using SecsGem.NetCore.State;
using SecsGem.NetCore.Test.Helper;

namespace SecsGem.NetCore.Test.Test
{
    /// <summary>
    /// The other side sends what is valid SECS-II but makes no sense, or does too much at once
    /// </summary>
    public class AdversarialTest : SecsGemTestBase
    {
        private FakeEquipment _equipment;

        private TaskCompletionSource _release;

        public override async Task Setup()
        {
            await base.Setup();
            _server.Equipment = _equipment = new FakeEquipment();
            _server.Feature.Edit(f =>
            {
                f.StatusVariables.Add(new StatusVariable { Id = 1, Name = "Temp", Value = 20 });
                f.EquipmentConstants.Add(new EquipmentConstant { Id = 3, Name = "Gain", Value = 1.5f });
                f.Commands.Add(new Command { Name = "START" });
                f.ProcessPrograms.Add(new ProcessProgram { Id = "P1", Body = new byte[] { 1 } });
            });
        }

        public override async Task TearDown()
        {
            _release?.TrySetResult();
            await base.TearDown();
        }

        private async Task AssertStillAnswers()
        {
            Assert.That(await _client.Function.S2F17DateAndTimeRequest(), Is.Not.Empty);
        }

        #region The host misbehaves

        /// <summary>
        /// Every handler that needs a body gets none
        /// </summary>
        [TestCase(1, 3)]
        [TestCase(1, 11)]
        [TestCase(1, 21)]
        [TestCase(1, 23)]
        [TestCase(2, 13)]
        [TestCase(2, 15)]
        [TestCase(2, 23)]
        [TestCase(2, 29)]
        [TestCase(2, 31)]
        [TestCase(2, 33)]
        [TestCase(2, 35)]
        [TestCase(2, 37)]
        [TestCase(2, 41)]
        [TestCase(2, 43)]
        [TestCase(2, 49)]
        [TestCase(2, 53)]
        [TestCase(2, 55)]
        [TestCase(5, 3)]
        [TestCase(5, 5)]
        [TestCase(6, 15)]
        [TestCase(6, 19)]
        [TestCase(6, 23)]
        [TestCase(7, 1)]
        [TestCase(7, 3)]
        [TestCase(7, 5)]
        [TestCase(7, 17)]
        [TestCase(10, 3)]
        [TestCase(10, 5)]
        [TestCase(10, 9)]
        public async Task Header_Only_Is_Illegal_Data(byte s, byte f)
        {
            var ex = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _client.Function.Send(new SecsMessage(s, f)));
            Assert.That((ex.SecsMessage.S, ex.SecsMessage.F), Is.EqualTo((9, (byte)HsmsErrorCode.IllegalData)));
            await AssertStillAnswers();
        }

        /// <summary>
        /// The equipment deleted it already, it must not be told so twice
        /// </summary>
        [Test]
        public async Task Same_Program_Twice_In_S7F17_Is_Deleted_Once()
        {
            var deleted = 0;
            _equipment.OnProgram = (_, change) =>
            {
                if (change == ProcessProgramChange.Deleted) Interlocked.Increment(ref deleted);
                return SECS_RESPONSE.ACKC7.Accept;
            };

            await _client.Function.S7F17DeleteProcessProgramSend(new[] { "P1", "P1" });
            Assert.That(deleted, Is.EqualTo(1));
            Assert.That(_server.Feature.ProcessPrograms, Is.Empty);
        }

        /// <summary>
        /// A float can not hold 1e300, it would become infinity
        /// </summary>
        [Test]
        public async Task Constant_That_Does_Not_Fit_Its_Type_Is_Refused()
        {
            var reply = await _client.Function.Send(new SecsMessage(2, 15) { SecsItem = Item.L(Item.L(Item.U4(3), Item.F8(1e300))) });
            Assert.That((SECS_RESPONSE.EAC)reply.SecsItem.FirstValue<byte>(), Is.EqualTo(SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange));
            Assert.That(_server.Feature.EquipmentConstants[0].Value, Is.EqualTo((SecsValue)1.5f));
        }

        /// <summary>
        /// An answer the host can act on, HCACK 3 with the parameter, instead of a stream 9 error
        /// </summary>
        [Test]
        public async Task Same_Parameter_Twice_Is_A_Parameter_Error()
        {
            var reply = await _client.Function.Send(new SecsMessage(2, 41)
            {
                SecsItem = Item.L(Item.A("START"), Item.L(Item.L(Item.A("LOT"), Item.A("A")), Item.L(Item.A("LOT"), Item.A("B"))))
            });
            Assert.That((reply.S, reply.F), Is.EqualTo((2, 42)));
            Assert.That((SECS_RESPONSE.HCACK)reply.SecsItem[0].FirstValue<byte>(), Is.EqualTo(SECS_RESPONSE.HCACK.ParameterError));
        }

        /// <summary>
        /// Valid SECS-II, the host should get S2F44 with an error and not stream 9
        /// </summary>
        [Test]
        public async Task Same_Stream_Twice_In_S2F43_Is_Answered()
        {
            var reply = await _client.Function.Send(new SecsMessage(2, 43)
            {
                SecsItem = Item.L(Item.L(Item.U1(6), Item.L(Item.U1(11))), Item.L(Item.U1(6), Item.L(Item.U1(1))))
            });
            Assert.That((reply.S, reply.F), Is.EqualTo((2, 44)));
        }

        /// <summary>
        /// The equipment hangs in ReadVariables. The host keeps asking, then leaves: the server has to notice and accept the next host.
        /// </summary>
        [Test]
        public async Task Hung_Equipment_Does_Not_Hide_A_Lost_Connection()
        {
            _release = new();
            var release = _release.Task;
            _equipment.OnRead = _ => release.Wait();

            // More than can wait for their reply
            for (var i = 0; i < 110; i++) _ = _client.Function.Send(new SecsMessage(1, 3) { SecsItem = Item.L(Item.U4(1)) }).ContinueWith(x => x.Exception);
            await Task.Delay(500);

            await _client.DisposeAsync();
            await _server.State.WaitForConnection(GemConnectionState.Disconnected, 5000);
        }

        #endregion

        #region The equipment misbehaves

        [SecsGemStream(1, 3)]
        [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
        public class ExtraValuesS1F3 : SecsGemServerStreamHandler
        {
            public override Task Execute() => Context.ReplyAsync(Item.L(Item.U4(1), Item.U4(2), Item.U4(3)));
        }

        [SecsGemStream(2, 13)]
        [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
        public class ExtraValuesS2F13 : SecsGemServerStreamHandler
        {
            public override Task Execute() => Context.ReplyAsync(Item.L(Item.U4(1), Item.U4(2), Item.U4(3)));
        }

        /// <summary>
        /// The reply has more values than ids were asked for: a SecsGemException, or the extra ones ignored, never an index error
        /// </summary>
        [Test]
        public async Task More_Values_Than_Asked_For()
        {
            _server.Handler.Register<ExtraValuesS1F3>();
            _server.Handler.Register<ExtraValuesS2F13>();

            foreach (var call in new Func<Task>[]
            {
                () => _client.Function.S1F3SelectedEquipmentStatusRequest(new SecsId[] { 1 }),
                () => _client.Function.S2F13EquipmentConstantRequest(new SecsId[] { 3 }),
            })
            {
                try
                {
                    await call();
                }
                catch (Exception ex)
                {
                    Assert.That(ex, Is.InstanceOf<SecsGemException>());
                }
            }
        }

        [Test]
        public async Task Exception_Without_Recovery_Message()
        {
            Assert.That(await _server.Function.S5F9ExceptionPostNotify("E1", "Type", "Broken", null), Is.True);
        }

        /// <summary>
        /// Replies whatever Body is
        /// </summary>
        public abstract class BadReply : SecsGemServerStreamHandler
        {
            public static Item Body;

            public override Task Execute() => Context.ReplyAsync(Body);
        }

        [SecsGemStream(1, 11)][SecsGemFunctionType(SecsGemFunctionType.ReadOnly)] public class BadS1F11 : BadReply { }
        [SecsGemStream(1, 17)][SecsGemFunctionType(SecsGemFunctionType.Communication)] public class BadS1F17 : BadReply { }
        [SecsGemStream(2, 41)][SecsGemFunctionType(SecsGemFunctionType.Operation)] public class BadS2F41 : BadReply { }
        [SecsGemStream(2, 43)][SecsGemFunctionType(SecsGemFunctionType.Configuration)] public class BadS2F43 : BadReply { }
        [SecsGemStream(5, 7)][SecsGemFunctionType(SecsGemFunctionType.ReadOnly)] public class BadS5F7 : BadReply { }
        [SecsGemStream(7, 5)][SecsGemFunctionType(SecsGemFunctionType.ReadOnly)] public class BadS7F5 : BadReply { }

        private static readonly object[] _badBodies =
        {
            new object[] { "header only", null },
            new object[] { "empty list", Item.L() },
            new object[] { "list of an empty list", Item.L(Item.L()) },
            new object[] { "U4 instead of a list", Item.U4(1) },
            new object[] { "list of text", Item.L(Item.A("x"), Item.A("y")) },
        };

        /// <summary>
        /// A reply of the wrong shape: the host gets a SecsGemException it can catch, never an index or null error
        /// </summary>
        [TestCaseSource(nameof(_badBodies))]
        public async Task Reply_Of_The_Wrong_Shape(string name, Item body)
        {
            BadReply.Body = body;
            foreach (var type in new[] { typeof(BadS1F11), typeof(BadS1F17), typeof(BadS2F41), typeof(BadS2F43), typeof(BadS5F7), typeof(BadS7F5) }) _server.Handler.Register(type);

            foreach (var call in new Func<Task>[]
            {
                () => _client.Function.S1F11StatusVariableNamelistRequest(),
                () => _client.Function.S1F17RequestOnline(),
                () => _client.Function.S2F41HostCommandSend("START", new()),
                () => _client.Function.S2F43ResetSpooling(new()),
                () => _client.Function.S5F7ListEnabledAlarmRequest(),
                () => _client.Function.S7F5ProcessProgramRequest("P1"),
            })
            {
                try
                {
                    await call();
                }
                catch (Exception ex)
                {
                    Assert.That(ex, Is.InstanceOf<SecsGemException>(), $"{name}: {ex}");
                }
            }
        }


        #endregion
    }
}
