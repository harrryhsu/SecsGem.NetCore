using Secs4Net;
using SecsGem.NetCore.Connection;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Handler.Server;
using SecsGem.NetCore.State;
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

        public override async Task Setup()
        {
            await base.Setup();
            _server.Feature.Edit(f => f.Commands.Add(new Command { Name = "START" }));
            _server.Feature.Edit(f => f.Commands.Add(new Command { Name = "STOP" }));
            _server.Feature.Edit(f => f.Terminals.Add(new Terminal { Id = 1 }));
            _server.Feature.Edit(f => f.EquipmentConstants.Add(new EquipmentConstant { Id = 2, Value = 50 }));
            _server.Feature.Edit(f => f.StatusVariables.Add(new StatusVariable { Id = 1, Value = "old" }));
            _server.Feature.Edit(f => f.StatusVariables.Add(new StatusVariable { Id = 5, Standard = GemVariable.ControlState }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task What_Is_Not_Implemented_Is_Refused(bool set)
        {
            if (set) Equipment.Target = new Empty();
            Assert.That((await _client.Function.S2F41HostCommandSend("START", new())).Code, Is.EqualTo(SECS_RESPONSE.HCACK.CannotDoNow));
            Assert.That(await _client.Function.S10F3TerminalDisplaySingle(1, "x"), Is.EqualTo(SECS_RESPONSE.ACKC10.WillNotBeDisplayed));
            Assert.That(await _client.Function.S2F31DateAndTimeSetRequest(DateTime.Now), Is.False);
            // The library can do these by itself
            Assert.That(await _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = 2, Value = 60 } }), Is.EqualTo(SECS_RESPONSE.EAC.Ok));
            Assert.That((await _client.Function.S1F3SelectedEquipmentStatusRequest(new SecsId[] { 1 }))[1].ToText(), Is.EqualTo("old"));
            Assert.That(await _server.Function.S10F1TerminalRequest(1, "x"), Is.EqualTo(SECS_RESPONSE.ACKC10.WillNotBeDisplayed));
        }

        [Test]
        public async Task Failed_Read_Is_Sent_Empty()
        {
            var fail = true;
            var errors = new List<SecsGemException>();
            Equipment.Target = new FakeEquipment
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
            Equipment.Target = new FakeEquipment { OnUnknown = _ => throw new Exception("Bug") };
            var ex = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _client.Function.Send(new SecsMessage(11, 1)));
            Assert.That((HsmsErrorCode)ex.SecsMessage.F, Is.EqualTo(HsmsErrorCode.UnrecognizedStream));
        }

        [Test]
        public async Task Crash_In_Error_Does_Not_Stop_Listening()
        {
            var busy = new TcpListener(IPAddress.Loopback, 0) { ExclusiveAddressUse = true };
            busy.Start();
            var errors = 0;
            Equipment.Target = new FakeEquipment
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

            _client = new(new SecsGemOption { Target = _server._option.Target }, Host.Self);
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
            await _client.State.WaitForConnection(GemConnectionState.Communicating, 3000);
        }

        [Test]
        public async Task Slow_Command_Does_Not_Block_Other_Messages()
        {
            using var stop = new ManualResetEventSlim();
            Equipment.Target = new FakeEquipment
            {
                OnCommand = x =>
                {
                    if (x.Command.Name == "STOP") stop.Set();
                    return stop.Wait(5000) ? SECS_RESPONSE.HCACK.Ok : SECS_RESPONSE.HCACK.CannotDoNow;
                }
            };

            var start = _client.Function.S2F41HostCommandSend("START", new());
            Assert.That((await _client.Function.S1F3SelectedEquipmentStatusRequest(new SecsId[] { 1 }))[1].ToText(), Is.EqualTo("old"));
            Assert.That(start.IsCompleted, Is.False);
            Assert.That((await _client.Function.S2F41HostCommandSend("STOP", new())).Code, Is.EqualTo(SECS_RESPONSE.HCACK.Ok));
            Assert.That((await start).Code, Is.EqualTo(SECS_RESPONSE.HCACK.Ok));
        }

        [Test]
        public async Task Constants_Are_Applied_One_After_The_Other()
        {
            var running = 0;
            var order = new List<int>();
            Equipment.Target = new FakeEquipment
            {
                OnConstants = x =>
                {
                    Assert.That(Interlocked.Increment(ref running), Is.EqualTo(1));
                    order.Add(x[0].Value.ToInt32());
                    Thread.Sleep(50);
                    Interlocked.Decrement(ref running);
                    return SECS_RESPONSE.EAC.Ok;
                }
            };
            var expected = Enumerable.Range(1, 8).ToList();
            var replies = new List<Task<SECS_RESPONSE.EAC>>();
            foreach (var x in expected)
            {
                replies.Add(_client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = 2, Value = x } }));
                await Task.Delay(10);
            }
            Assert.That(await Task.WhenAll(replies), Is.All.EqualTo(SECS_RESPONSE.EAC.Ok));
            Assert.That(order, Is.EqualTo(expected));
            Assert.That(_server.Feature.EquipmentConstants[0].Value.ToInt32(), Is.EqualTo(8));
        }

        [Test]
        public async Task Refused_Constant_Keeps_What_The_Operator_Set_Meanwhile()
        {
            SecsValue seen = default;
            Equipment.Target = new FakeEquipment
            {
                OnConstants = x =>
                {
                    seen = _server.Feature.EquipmentConstants[0].Value;
                    // Only a copy
                    x[0].Value = 1;
                    _server.Function.SetEquipmentConstant(2, 90);
                    return SECS_RESPONSE.EAC.Busy;
                }
            };
            Assert.That(await _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = 2, Value = 60 } }), Is.EqualTo(SECS_RESPONSE.EAC.Busy));
            Assert.That(seen.ToInt32(), Is.EqualTo(50));
            Assert.That(_server.Feature.EquipmentConstants[0].Value.ToInt32(), Is.EqualTo(90));
        }

        [Test]
        public async Task Waiting_Change_Is_Not_Made_After_The_Operator_Took_Control()
        {
            using var first = new ManualResetEventSlim();
            using var entered = new ManualResetEventSlim();
            var calls = 0;
            Equipment.Target = new FakeEquipment
            {
                OnConstants = _ =>
                {
                    calls++;
                    entered.Set();
                    first.Wait(5000);
                    return SECS_RESPONSE.EAC.Ok;
                }
            };
            Task<SECS_RESPONSE.EAC> Set(int value) => _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = 2, Value = value } });

            var accepted = Set(60);
            Assert.That(entered.Wait(3000));
            var waiting = Set(70);
            // Behind it in the line
            await _client.Function.S1F3SelectedEquipmentStatusRequest(new SecsId[] { 1 });
            await _server.Function.GoOffline();
            first.Set();
            Assert.That(await accepted, Is.EqualTo(SECS_RESPONSE.EAC.Ok));
            var ex = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => waiting);
            Assert.That(ex.SecsMessage.F, Is.EqualTo(0));
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(_server.Feature.EquipmentConstants[0].Value.ToInt32(), Is.EqualTo(60));
        }

        [SecsGemStream(1, 99)]
        [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
        private sealed class LateHandler : SecsGemServerStreamHandler
        {
            public override async Task Execute()
            {
                var mode = Context.Message.SecsItem.GetString();
                Context.ReplyLater(async () =>
                {
                    await Task.Delay(50);
                    if (mode == "crash") throw new Exception("Bug");
                    if (mode == "ok") await Context.ReplyAsync(Context.Message.SecsItem);
                });
                if (mode == "both") await Context.ReplyAsync(Item.A("now"));
                if (mode == "early") throw new Exception("Bug");
            }
        }

        [TestCase("ok", null)]
        [TestCase("both", null)]
        [TestCase("crash", 7)]
        [TestCase("early", 7)]
        [TestCase("forgot", 7)]
        public async Task Own_Handler_Replies_Later(string mode, int? error)
        {
            _server.Handler.Register<LateHandler>();
            var message = new SecsMessage(1, 99) { SecsItem = Item.A(mode) };
            if (error == null)
            {
                Assert.That((await _client.Function.Send(message)).SecsItem.GetString(), Is.EqualTo(mode == "ok" ? "ok" : "now"));
                return;
            }
            var ex = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _client.Function.Send(message));
            Assert.That((ex.SecsMessage.S, ex.SecsMessage.F), Is.EqualTo((9, error)));
        }

        /// <summary>
        /// More than the limit at once, nothing waits and every message gets an answer
        /// </summary>
        [Test]
        public async Task Many_Slow_Messages_Are_All_Answered()
        {
            Equipment.Target = new FakeEquipment { OnUnknown = x => new SecsMessage(11, 2, false) };
            var replies = await Task.WhenAll(Enumerable.Range(0, 300).Select(async _ =>
            {
                try
                {
                    return (await _client.Function.Send(new SecsMessage(11, 1))).F;
                }
                catch (SecsGemTransactionException ex)
                {
                    return ex.SecsMessage.F;
                }
            }));
            Assert.That(replies, Is.All.EqualTo(2).Or.EqualTo(0));
            Assert.That(replies, Has.Some.EqualTo(2));
        }

        /// <summary>
        /// A host that keeps sending does not stall the equipment, what is over the limit is refused right away
        /// </summary>
        [Test]
        public async Task Too_Many_Pending_Replies_Are_Refused()
        {
            using var release = new ManualResetEventSlim();
            var started = 0;
            ThreadPool.GetMinThreads(out var workers, out var io);
            ThreadPool.SetMinThreads(50, io);
            try
            {
                Equipment.Target = new FakeEquipment
                {
                    OnCommand = x =>
                    {
                        if (x.Command.Name != "START") return SECS_RESPONSE.HCACK.Ok;
                        Interlocked.Increment(ref started);
                        release.Wait(10000);
                        return SECS_RESPONSE.HCACK.Ok;
                    }
                };
                var running = Enumerable.Range(0, HsmsLink.MaxPendingReplies).Select(_ => _client.Function.S2F41HostCommandSend("START", new())).ToList();
                for (var i = 0; i < 200 && Volatile.Read(ref started) < running.Count; i++) await Task.Delay(20);
                Assert.That(started, Is.EqualTo(running.Count));

                Assert.That((await _client.Function.S2F41HostCommandSend("STOP", new())).Code, Is.EqualTo(SECS_RESPONSE.HCACK.CannotDoNow));
                Assert.That(await _client.Function.S2F15NewEquipmentConstantSend(new[] { new EquipmentConstant { Id = 2, Value = 60 } }), Is.EqualTo(SECS_RESPONSE.EAC.Busy));
                var read = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _client.Function.S1F3SelectedEquipmentStatusRequest(new SecsId[] { 1 }));
                Assert.That(read.SecsMessage.F, Is.EqualTo(0));
                // Answered right away, it never waited
                Assert.That(await _client.Function.S1F1AreYouOnline(), Is.True);

                release.Set();
                foreach (var x in running) Assert.That((await x).Code, Is.EqualTo(SECS_RESPONSE.HCACK.Ok));
                Assert.That((await _client.Function.S2F41HostCommandSend("STOP", new())).Code, Is.EqualTo(SECS_RESPONSE.HCACK.Ok));
            }
            finally
            {
                release.Set();
                ThreadPool.SetMinThreads(workers, io);
            }
        }

        /// <summary>
        /// What the last connection left running does not count for the next one
        /// </summary>
        [Test]
        public async Task New_Session_Has_Its_Own_Limit()
        {
            using var release = new ManualResetEventSlim();
            var started = 0;
            ThreadPool.GetMinThreads(out var workers, out var io);
            ThreadPool.SetMinThreads(50, io);
            try
            {
                Equipment.Target = new FakeEquipment
                {
                    OnCommand = x =>
                    {
                        if (x.Command.Name != "START") return SECS_RESPONSE.HCACK.Ok;
                        Interlocked.Increment(ref started);
                        release.Wait(10000);
                        return SECS_RESPONSE.HCACK.Ok;
                    }
                };
                var lost = Enumerable.Range(0, HsmsLink.MaxPendingReplies).Select(_ => _client.Function.S2F41HostCommandSend("START", new())).ToList();
                for (var i = 0; i < 200 && Volatile.Read(ref started) < lost.Count; i++) await Task.Delay(20);
                await _client.DisposeAsync();
                foreach (var x in lost) await AssertEx.ThrowAsync<SecsGemConnectionException>(() => x);
                await _server.State.WaitForConnection(GemConnectionState.Disconnected, 3000);

                _client = new(new SecsGemOption { Target = Target, T3 = 5000 }, Host.Self);
                await _client.ConnectAsync();
                await _client.State.WaitForConnection(GemConnectionState.Communicating, 3000);
                await _client.Function.S1F17RequestOnline();
                Assert.That((await _client.Function.S2F41HostCommandSend("STOP", new())).Code, Is.EqualTo(SECS_RESPONSE.HCACK.Ok));
            }
            finally
            {
                release.Set();
                ThreadPool.SetMinThreads(workers, io);
            }
        }

        /// <summary>
        /// Connecting again does not let a host leave more and more work running
        /// </summary>
        [Test]
        public async Task Reconnecting_Does_Not_Get_Around_The_Limit()
        {
            using var release = new ManualResetEventSlim();
            var started = 0;
            ThreadPool.GetMinThreads(out var workers, out var io);
            ThreadPool.SetMinThreads(150, io);
            try
            {
                Equipment.Target = new FakeEquipment
                {
                    OnCommand = x =>
                    {
                        if (x.Command.Name != "START") return SECS_RESPONSE.HCACK.Ok;
                        Interlocked.Increment(ref started);
                        release.Wait(10000);
                        return SECS_RESPONSE.HCACK.Ok;
                    }
                };
                var expected = 0;
                for (var session = 0; session * HsmsLink.MaxPendingReplies < SecsGemServerRequestHandler.MaxRunningReplies; session++)
                {
                    if (session > 0)
                    {
                        _client = new(new SecsGemOption { Target = Target, T3 = 10000 }, Host.Self);
                        await _client.ConnectAsync();
                        await _client.State.WaitForConnection(GemConnectionState.Communicating, 3000);
                        await _client.Function.S1F17RequestOnline();
                    }
                    for (var i = 0; i < HsmsLink.MaxPendingReplies; i++) _ = _client.Function.S2F41HostCommandSend("START", new()).ContinueWith(_ => { });
                    expected += HsmsLink.MaxPendingReplies;
                    for (var i = 0; i < 200 && Volatile.Read(ref started) < expected; i++) await Task.Delay(20);
                    await _client.DisposeAsync();
                    await _server.State.WaitForConnection(GemConnectionState.Disconnected, 3000);
                }
                Assert.That(started, Is.EqualTo(SecsGemServerRequestHandler.MaxRunningReplies));

                _client = new(new SecsGemOption { Target = Target, T3 = 5000 }, Host.Self);
                await _client.ConnectAsync();
                await _client.State.WaitForConnection(GemConnectionState.Communicating, 3000);
                await _client.Function.S1F17RequestOnline();
                Assert.That((await _client.Function.S2F41HostCommandSend("STOP", new())).Code, Is.EqualTo(SECS_RESPONSE.HCACK.CannotDoNow));

                release.Set();
                for (var i = 0; i < 100 && (await _client.Function.S2F41HostCommandSend("STOP", new())).Code != SECS_RESPONSE.HCACK.Ok; i++) await Task.Delay(20);
                Assert.That((await _client.Function.S2F41HostCommandSend("STOP", new())).Code, Is.EqualTo(SECS_RESPONSE.HCACK.Ok));
            }
            finally
            {
                release.Set();
                ThreadPool.SetMinThreads(workers, io);
            }
        }

        /// <summary>
        /// The change waits for its turn behind another one
        /// </summary>
        [Test]
        public async Task Waiting_Change_Does_Not_Start_After_The_Operator_Took_Control()
        {
            using var release = new ManualResetEventSlim();
            using var entered = new ManualResetEventSlim();
            var calls = 0;
            Equipment.Target = new FakeEquipment
            {
                OnConstants = _ =>
                {
                    if (Interlocked.Increment(ref calls) == 1)
                    {
                        entered.Set();
                        release.Wait(5000);
                    }
                    return SECS_RESPONSE.EAC.Ok;
                }
            };
            EquipmentConstant[] Speed(int value) => new[] { new EquipmentConstant { Id = 2, Value = value } };

            var first = _client.Function.S2F15NewEquipmentConstantSend(Speed(60));
            Assert.That(entered.Wait(3000));
            var second = _client.Function.S2F15NewEquipmentConstantSend(Speed(70));
            await Task.Delay(100);
            Assert.That(second.IsCompleted, Is.False);
            await _server.Function.GoOffline();
            release.Set();
            Assert.That(await first, Is.EqualTo(SECS_RESPONSE.EAC.Ok));
            var ex = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => second);
            Assert.That(ex.SecsMessage.F, Is.EqualTo(0));
            Assert.That(calls, Is.EqualTo(1));
        }

        [Test]
        public async Task Waiting_Change_Of_A_Closed_Connection_Is_Dropped()
        {
            using var first = new ManualResetEventSlim();
            using var entered = new ManualResetEventSlim();
            var applied = new List<int>();
            Equipment.Target = new FakeEquipment
            {
                OnConstants = x =>
                {
                    applied.Add(x[0].Value.ToInt32());
                    entered.Set();
                    first.Wait(5000);
                    return SECS_RESPONSE.EAC.Ok;
                }
            };
            EquipmentConstant[] Speed(int value) => new[] { new EquipmentConstant { Id = 2, Value = value } };

            var lost = new[] { _client.Function.S2F15NewEquipmentConstantSend(Speed(60)) }.ToList();
            Assert.That(entered.Wait(3000));
            lost.Add(_client.Function.S2F15NewEquipmentConstantSend(Speed(70)));
            await _client.Function.S1F3SelectedEquipmentStatusRequest(new SecsId[] { 1 });
            await _client.DisposeAsync();
            foreach (var x in lost) await AssertEx.ThrowAsync<SecsGemConnectionException>(() => x);
            await _server.State.WaitForConnection(GemConnectionState.Disconnected, 3000);

            // A new session is online before it is its turn
            _client = new(new SecsGemOption { Target = Target, T3 = 5000 }, Host.Self);
            await _client.ConnectAsync();
            await _client.State.WaitForConnection(GemConnectionState.Communicating, 3000);
            await _client.Function.S1F17RequestOnline();
            var next = _client.Function.S2F15NewEquipmentConstantSend(Speed(80));
            first.Set();
            Assert.That(await next, Is.EqualTo(SECS_RESPONSE.EAC.Ok));
            Assert.That(applied, Is.EqualTo(new[] { 60, 80 }));
        }
    }
}
