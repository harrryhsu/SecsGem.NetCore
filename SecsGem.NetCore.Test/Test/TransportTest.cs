using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State;
using SecsGem.NetCore.Test.Helper;
using System.Buffers.Binary;
using System.Net.Sockets;

namespace SecsGem.NetCore.Test.Test
{
    /// <summary>
    /// Talks to the server with hand written bytes, a mistake shared by our client and server can not hide here
    /// </summary>
    public class TransportTest : SecsGemTestBase
    {
        private TcpClient _host;

        public override async Task Setup()
        {
            _client = new(new SecsGemOption { Target = Target, T3 = 1000 });
            _server = new(new SecsGemOption { Target = Target, StandardIdStart = null, T3 = 1000, T7 = 1000 });
            await _server.StartAsync();
        }

        [TearDown]
        public override async Task TearDown()
        {
            _host?.Dispose();
            _host = null;
            await base.TearDown();
        }

        private static byte[] Frame(byte[] header, params byte[] body)
        {
            var length = new byte[4];
            BinaryPrimitives.WriteInt32BigEndian(length, header.Length + body.Length);
            return length.Concat(header).Concat(body).ToArray();
        }

        private static readonly byte[] SelectReq = Frame(new byte[] { 0xFF, 0xFF, 0, 0, 0, 1, 0, 0, 0, 1 });

        private static byte[] Primary(byte s, byte f, byte id, params byte[] body)
            => Frame(new byte[] { 0, 0, (byte)(s | 0x80), f, 0, 0, 0, 0, 0, id }, body);

        private async Task<byte[]> Read()
        {
            using var cts = new CancellationTokenSource(3000);
            var length = new byte[4];
            await _host.GetStream().ReadExactlyAsync(length, cts.Token);
            var frame = new byte[BinaryPrimitives.ReadInt32BigEndian(length)];
            await _host.GetStream().ReadExactlyAsync(frame, cts.Token);
            return frame;
        }

        private async Task Write(byte[] bytes) => await _host.GetStream().WriteAsync(bytes);

        /// <summary>
        /// Raw host up to control online, retries since the port is closed for a moment between two sessions
        /// </summary>
        private async Task Connect(bool again = false)
        {
            for (var i = 0; ; i++)
            {
                try
                {
                    _host = new TcpClient { NoDelay = true };
                    await _host.ConnectAsync(Target);
                    break;
                }
                catch (SocketException) when (i < 5)
                {
                    await Task.Delay(100);
                }
            }

            await Write(SelectReq);
            Assert.That(await Read(), Is.EqualTo(new byte[] { 0xFF, 0xFF, 0, 0, 0, 2, 0, 0, 0, 1 }));
            // The equipment asks on its own, both directions are valid at the same time
            var request = await Read();
            Assert.That(request[2..4], Is.EqualTo(new byte[] { 0x80 | 1, 13 }));
            await Write(Frame(new byte[] { 0, 0, 1, 14, 0, 0 }.Concat(request[6..10]).ToArray(), 0x01, 0x02, 0x21, 0x01, 0x00, 0x01, 0x00));
            await Write(Primary(1, 13, 2, 0x01, 0x00));
            Assert.That((await Read())[..14], Is.EqualTo(new byte[] { 0, 0, 1, 14, 0, 0, 0, 0, 0, 2, 0x01, 0x02, 0x21, 0x01 }));
            await Write(Primary(1, 17, 3));
            Assert.That(await Read(), Is.EqualTo(new byte[] { 0, 0, 1, 18, 0, 0, 0, 0, 0, 3, 0x21, 0x01, (byte)(again ? 2 : 0) }));
        }

        [Test]
        public async Task Long_Item_Has_Big_Endian_Length()
        {
            await Connect();
            _server.Feature.Edit(f => f.ProcessPrograms.Add(new ProcessProgram { Id = "A", Body = new byte[300] }));
            await Write(Primary(7, 5, 4, 0x41, 0x01, (byte)'A'));

            var reply = await Read();
            Assert.That(reply[10..18], Is.EqualTo(new byte[] { 0x01, 0x02, 0x41, 0x01, (byte)'A', 0x22, 0x01, 0x2C }));
            Assert.That(reply, Has.Length.EqualTo(18 + 300));

            var body = new byte[] { 0x01, 0x02, 0x41, 0x01, (byte)'A', 0x22, 0x01, 0x2C }.Concat(Enumerable.Repeat((byte)7, 300)).ToArray();
            await Write(Primary(7, 3, 5, body));
            Assert.That((await Read())[10..], Is.EqualTo(new byte[] { 0x21, 0x01, 0x00 }));
            Assert.That(_server.Feature.ProcessPrograms[0].Body, Is.EqualTo(body[8..]));
        }

        [Test]
        public async Task Length_Counts_Bytes_Not_Items()
        {
            await Connect();
            for (uint i = 0; i < 300; i++) _server.Feature.Edit(f => f.StatusVariables.Add(new StatusVariable { Id = i }));

            // S1F11 with 100 ids in the list, S5F5 with 100 ids in a single 400 byte U4
            var ids = Enumerable.Range(0, 100).SelectMany(x => new byte[] { 0, 0, 0, (byte)x }).ToArray();
            await Write(Primary(5, 5, 4, new byte[] { 0xB2, 0x01, 0x90 }.Concat(ids).ToArray()));
            Assert.That((await Read())[10..12], Is.EqualTo(new byte[] { 0x01, 100 }));

            await Write(Primary(1, 11, 5, 0x01, 0x00));
            Assert.That((await Read())[10..13], Is.EqualTo(new byte[] { 0x02, 0x01, 0x2C }));
        }

        [Test]
        public async Task Equipment_Reports_What_It_Did_Not_Get()
        {
            await Connect();
            var send = _server.Function.Send(new Secs4Net.SecsMessage(1, 1));
            var request = await Read();
            var error = await Read();
            Assert.That(error[2..4], Is.EqualTo(new byte[] { 9, 9 }));
            // The body is the header of the message without reply
            Assert.That(error[10..], Is.EqualTo(new byte[] { 0x21, 10 }.Concat(request[..10])));
            Assert.ThrowsAsync<SecsGemConnectionException>(() => send);

            _server._option.ConversationTimeout = 200;
            await Write(Primary(7, 1, 5, 0x01, 0x02, 0x41, 0x01, (byte)'A', 0xB1, 0x04, 0, 0, 0, 1));
            Assert.That((await Read())[3], Is.EqualTo(2));
            error = await Read();
            Assert.That(error[2..4], Is.EqualTo(new byte[] { 9, 13 }));
            Assert.That(error[10..], Is.EqualTo(new byte[] { 0x01, 0x02, 0x41, 0x06 }.Concat("S07F03"u8.ToArray()).Concat(new byte[] { 0x41, 0x01, (byte)'A' })));
        }

        [Test]
        public async Task W_Bit_And_Non_Ascii_Text()
        {
            await Connect();
            _server.Feature.Edit(f => f.Alarms.Add(new Alarm { Id = 1, Enabled = true, Description = "90\u00B0C" }));
            var send = _server.Function.S5F1AlarmReportSend(1);

            var request = await Read();
            Assert.That(request[2], Is.EqualTo(0x80 | 5));
            Assert.That(request[^7..], Is.EqualTo(new byte[] { 0x41, 0x05, (byte)'9', (byte)'0', 0xC2, 0xB0, (byte)'C' }));

            await Write(Frame(new byte[] { 0, 0, 5, 2, 0, 0 }.Concat(request[6..10]).ToArray(), 0x21, 0x01, 0x00));
            await send;
        }

        [Test]
        public async Task No_Reply_Without_W_Bit()
        {
            await Connect();
            var message = Primary(1, 1, 4);
            message[6] &= 0x7F;
            await Write(message);
            await Write(Primary(1, 1, 5));
            Assert.That((await Read())[9], Is.EqualTo(5));
        }

        [Test]
        public async Task Fragmented_And_Coalesced_Frames()
        {
            await Connect();
            foreach (var b in Primary(2, 17, 4))
            {
                await Write(new[] { b });
                await Task.Delay(5);
            }
            Assert.That((await Read())[9], Is.EqualTo(4));

            await Write(Primary(2, 17, 5).Concat(Primary(2, 17, 6)).ToArray());
            Assert.That((await Read())[9], Is.EqualTo(5));
            Assert.That((await Read())[9], Is.EqualTo(6));
        }

        [TestCase(5_000)]
        [TestCase(1_000_000)]
        public async Task Large_Message(int size)
        {
            await _client.ConnectAsync();
            await _client.State.WaitForConnection(GemConnectionState.Communicating);
            await _client.Function.S1F17RequestOnline();

            var body = Enumerable.Range(0, size).Select(x => (byte)x).ToArray();
            await _client.Function.S7F1ProcessProgramLoadInquire("A", (uint)size);
            await _client.Function.S7F3ProcessProgramSend("A", body);
            Assert.That(_server.Feature.ProcessPrograms[0].Body, Is.EqualTo(body));
            Assert.That((await _client.Function.S7F5ProcessProgramRequest("A")).Body, Is.EqualTo(body));
        }

        [Test]
        public async Task Server_Accepts_Again_After_Any_Disconnect()
        {
            for (var i = 0; i < 12; i++)
            {
                await Connect(i > 0);
                if (i % 3 == 0) _host.LingerState = new LingerOption(true, 0); // RST
                if (i % 3 == 1) await Write(Frame(new byte[] { 0xFF, 0xFF, 0, 0, 0, 9, 0, 0, 0, 9 })); // Separate.req, then close right after
                _host.Dispose();
                await _server.State.WaitForConnection(GemConnectionState.Disconnected);
            }
        }

        [Test]
        public async Task Client_Notices_Server_Drop_And_Connects_Again()
        {
            await _client.ConnectAsync();
            await _client.State.WaitForConnection(GemConnectionState.Communicating);
            await _server.Function.Separate();
            await _client.State.WaitForConnection(GemConnectionState.Disconnected);
            await _server.State.WaitForConnection(GemConnectionState.Disconnected);
            await Task.Delay(200);

            await _client.ConnectAsync();
            await _client.State.WaitForConnection(GemConnectionState.Communicating);
        }

        [Test]
        public async Task Pending_Request_Fails_When_Connection_Drops()
        {
            await Connect();
            _server.Feature.Edit(f => f.Alarms.Add(new Alarm { Id = 1, Enabled = true }));
            var alarm = _server.Function.S5F1AlarmReportSend(1);
            await Read();
            var send = _server.Function.Send(new Secs4Net.SecsMessage(99, 1));
            await Read();
            _host.Dispose();
            var ex = await AssertEx.ThrowAsync<SecsGemConnectionException>(() => send);
            Assert.That(ex.Code, Is.EqualTo("disposed"));
            // Without spooling a lost connection only means that the host did not get it
            Assert.That(await alarm, Is.False);
        }

        [Test]
        public async Task Connect_Failure_Throws()
        {
            await _server.DisposeAsync();
            await AssertEx.ThrowAsync<SecsGemConnectionException>(() => _client.ConnectAsync());
            Assert.That(_client.State.Connection, Is.EqualTo(GemConnectionState.Disconnected));
        }

        [Test]
        public async Task Blocking_After_A_Reply_Does_Not_Stall_Receiving()
        {
            await _client.ConnectAsync();
            await _client.State.WaitForConnection(GemConnectionState.Communicating);
            await _client.Function.S1F17RequestOnline().ConfigureAwait(false);
            Assert.That(_client.Function.S2F17DateAndTimeRequest().GetAwaiter().GetResult(), Is.Not.Empty);
        }

        [Test]
        public async Task Abort_Has_Code()
        {
            await _client.ConnectAsync();
            await _client.State.WaitForConnection(GemConnectionState.Communicating);
            var ex = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _client.Function.S2F17DateAndTimeRequest());
            Assert.That(ex.Code, Is.EqualTo("abort"));
        }

        [Test]
        public async Task Failing_Host_Still_Disconnects()
        {
            // A failing host can not keep the state from following the connection
            _client.Host = new FakeHost { OnConnection = (_, _) => throw new Exception("Handler failed") };
            await _client.ConnectAsync();
            await _client.State.WaitForConnection(GemConnectionState.Communicating);
            await _server.DisposeAsync();
            await _client.State.WaitForConnection(GemConnectionState.Disconnected);
        }

        [SecsGem.NetCore.Handler.Common.SecsGemStream(1, 13)]
        [SecsGem.NetCore.Handler.Common.SecsGemFunctionType(SecsGem.NetCore.Handler.Common.SecsGemFunctionType.Communication)]
        public class RefuseCommunication : SecsGem.NetCore.Handler.Server.SecsGemServerStreamHandler
        {
            public static int Attempts;

            public override async Task Execute()
            {
                Attempts++;
                await Context.ReplyAsync(Secs4Net.Item.L(Secs4Net.Item.B(1), Secs4Net.Item.L()));
            }
        }

        [SecsGem.NetCore.Handler.Common.SecsGemStream(1, 13)]
        [SecsGem.NetCore.Handler.Common.SecsGemFunctionType(SecsGem.NetCore.Handler.Common.SecsGemFunctionType.Communication)]
        public class HostRefusesCommunication : SecsGem.NetCore.Handler.Client.SecsGemClientStreamHandler
        {
            public override Task Execute() => Context.ReplyAsync(Secs4Net.Item.L(Secs4Net.Item.B(1), Secs4Net.Item.L()));
        }

        [Test]
        public async Task Rejected_Communication_Is_Not_Retried_In_A_Loop()
        {
            RefuseCommunication.Attempts = 0;
            _server.Handler.Register<RefuseCommunication>();
            _client.Handler.Register<HostRefusesCommunication>();
            var ex = await AssertEx.ThrowAsync<SecsGemConnectionException>(() => _client.ConnectAsync());
            Assert.That(ex.Code, Is.EqualTo("not_established"));
            Assert.That(RefuseCommunication.Attempts, Is.EqualTo(1));
        }

        [Test]
        public async Task Not_Selected_Connection_Is_Dropped_After_T7()
        {
            _host = new TcpClient();
            await _host.ConnectAsync(Target);
            var read = await _host.GetStream().ReadAsync(new byte[1]).AsTask().WaitAsync(TimeSpan.FromSeconds(3));
            Assert.That(read, Is.EqualTo(0));
        }

        [Test]
        public async Task Server_Can_Be_Stopped_Twice()
        {
            await Connect();
            await _server.StopAsync();
            await _server.DisposeAsync();
        }

        [Test]
        public async Task Other_Device_Id_Is_Rejected()
        {
            await Connect();
            // Not function 1, secs4net does not check the device id of those
            var message = Primary(2, 17, 4);
            message[5] = 9;
            await Write(message);
            var reply = await Read();
            Assert.That(reply[2..4], Is.EqualTo(new byte[] { 9, 1 }));
        }

        [TestCase(5, 5)]
        [TestCase(2, 15)]
        [TestCase(2, 41)]
        [TestCase(1, 3)]
        public async Task Deeply_Nested_List_Does_Not_Crash(byte s, byte f)
        {
            await Connect();
            _server.Feature.Edit(f => f.EquipmentConstants.Add(new EquipmentConstant { Id = 1, Value = 1 }));
            var nested = Enumerable.Repeat(new byte[] { 0x01, 0x01 }, 200_000).SelectMany(x => x).Concat(new byte[] { 0x01, 0x00 });
            byte[] body = (s, f) switch
            {
                (2, 15) => new byte[] { 0x01, 0x01, 0x01, 0x02, 0xB1, 0x04, 0, 0, 0, 1 }.Concat(nested).ToArray(),
                (2, 41) => new byte[] { 0x01, 0x02, 0x41, 0x01, (byte)'A', 0x01, 0x01, 0x01, 0x02, 0x41, 0x01, (byte)'B' }.Concat(nested).ToArray(),
                _ => nested.ToArray(),
            };
            await Write(Primary(s, f, 4, body));
            Assert.That((await Read())[2..4], Is.EqualTo(new byte[] { 9, 7 }));

            await Write(Primary(1, 1, 5));
            Assert.That((await Read())[2..4], Is.EqualTo(new byte[] { 1, 2 }));
        }
    }
}
