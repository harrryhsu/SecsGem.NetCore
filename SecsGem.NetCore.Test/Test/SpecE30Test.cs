using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State;
using SecsGem.NetCore.Test.Helper;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Test.Test
{
    /// <summary>
    /// SEMI E30 (GEM) and the item limits of SEMI E5 the messages of GEM use
    /// </summary>
    public class SpecE30Test : SecsGemTestBase
    {
        private FakeEquipment _equipment;

        public override async Task Setup()
        {
            await base.Setup();
            _server.Equipment = _equipment = new FakeEquipment();
            _server.Feature.Edit(f =>
            {
                f.StatusVariables.Add(new StatusVariable { Id = 1, Name = "Temp", Value = 20 });
                f.Alarms.Add(new Alarm { Id = 7, Description = "Hot" });
                f.Commands.Add(new Command { Name = "START" });
            });
        }

        private async Task Enter(GemControlState state)
        {
            switch (state)
            {
                case GemControlState.EquipmentOffline: await _server.Function.GoOffline(); break;
                case GemControlState.HostOffline: await _client.Function.S1F15RequestOffLine(); break;
                case GemControlState.OnlineLocal: await _server.Function.GoOnlineLocal(); break;
            }
            Assert.That(_server.State.Control, Is.EqualTo(state));
        }

        /// <returns>False if the equipment answered with SxF0</returns>
        private async Task<bool> Accepted(byte s, byte f, Item item)
        {
            try
            {
                var reply = await _client.Function.Send(new SecsMessage(s, f) { SecsItem = item });
                Assert.That((reply.S, reply.F), Is.EqualTo((s, (byte)(f + 1))), $"S{s}F{f}");
                return true;
            }
            catch (SecsGemTransactionException ex) when (ex.SecsMessage.F == 0)
            {
                Assert.That(ex.SecsMessage.S, Is.EqualTo(s), $"S{s}F{f}");
                return false;
            }
        }

        // Read, set up, operate
        private static readonly (byte S, byte F, Item Item, string Kind)[] Messages =
        {
            (1, 3, L(), "read"),
            (1, 11, L(), "read"),
            (1, 21, L(), "read"),
            (1, 23, L(), "read"),
            (2, 13, L(), "read"),
            (2, 17, null, "read"),
            (2, 29, L(), "read"),
            (2, 51, null, "read"),
            (2, 53, L(), "read"),
            (2, 55, L(), "read"),
            (2, 57, null, "read"),
            (5, 5, L(), "read"),
            (5, 7, null, "read"),
            (7, 19, null, "read"),
            (2, 33, L(U4(0), L(L(U4(50), L(U4(1))))), "setup"),
            (2, 35, L(U4(0), L()), "setup"),
            (2, 37, L(Boolean(true), L()), "setup"),
            (5, 3, L(B(128), U4(7)), "setup"),
            (2, 41, L(A("START"), L()), "operate"),
            (2, 15, L(), "operate"),
            (7, 3, L(A("P"), B(1)), "operate"),
            (7, 17, L(A("NOPE")), "operate"),
        };

        /// <summary>
        /// E30 control state model: offline answers everything but S1F13 and S1F17 with SxF0, online local lets the host
        /// read and set up but not operate, online remote allows everything
        /// </summary>
        [TestCase(GemControlState.EquipmentOffline, "")]
        [TestCase(GemControlState.HostOffline, "")]
        [TestCase(GemControlState.OnlineLocal, "read,setup")]
        [TestCase(GemControlState.OnlineRemote, "read,setup,operate")]
        public async Task Messages_Allowed_In_Each_Control_State(GemControlState state, string allowed)
        {
            await Enter(state);
            var kinds = allowed.Split(',', StringSplitOptions.RemoveEmptyEntries);
            foreach (var (s, f, item, kind) in Messages)
            {
                Assert.That(await Accepted(s, f, item), Is.EqualTo(kinds.Contains(kind)), $"S{s}F{f} in {state}");
            }
            Assert.That(await Accepted(1, 1, null), Is.EqualTo(state >= GemControlState.OnlineLocal), $"S1F1 in {state}");
        }

        /// <summary>
        /// The host may always establish communication, whatever the control state
        /// </summary>
        [TestCase(GemControlState.EquipmentOffline)]
        [TestCase(GemControlState.HostOffline)]
        [TestCase(GemControlState.OnlineLocal)]
        [TestCase(GemControlState.OnlineRemote)]
        public async Task S1F13_In_Every_Control_State(GemControlState state)
        {
            await Enter(state);
            var reply = await _client.Function.Send(new SecsMessage(1, 13) { SecsItem = L() });
            Assert.That(reply.SecsItem[0].FirstValue<byte>(), Is.EqualTo(0));
            Assert.That(_server.State.Control, Is.EqualTo(state));
        }

        /// <summary>
        /// ONLACK: 0 accepted, 1 not allowed, 2 already online
        /// </summary>
        [TestCase(GemControlState.EquipmentOffline, 1)]
        [TestCase(GemControlState.HostOffline, 0)]
        [TestCase(GemControlState.OnlineLocal, 2)]
        [TestCase(GemControlState.OnlineRemote, 2)]
        public async Task S1F17_Ack_In_Each_Control_State(GemControlState state, int ack)
        {
            await Enter(state);
            var reply = await _client.Function.Send(new SecsMessage(1, 17));
            Assert.That(reply.SecsItem.FirstValue<byte>(), Is.EqualTo(ack));
        }

        /// <summary>
        /// The equipment checks the time: it gets it as the host sent it, and a refusal is TIACK 1
        /// </summary>
        [TestCase("garbage")]
        [TestCase("2026133025000000")]
        [TestCase("")]
        public async Task Invalid_Time_Is_Refused_By_The_Equipment(string time)
        {
            string received = null;
            _equipment.OnTime = x => { received = x; return false; };
            var reply = await _client.Function.Send(new SecsMessage(2, 31) { SecsItem = A(time) });
            Assert.That(reply.SecsItem.FirstValue<byte>(), Is.EqualTo(1));
            Assert.That(received, Is.EqualTo(time));
        }

        /// <summary>
        /// E5: replies carry the formats the standard gives them
        /// </summary>
        [Test]
        public async Task Acks_Are_Binary()
        {
            foreach (var (s, f, item) in new (byte, byte, Item)[]
            {
                (2, 33, L(U4(0), L())),
                (2, 35, L(U4(0), L())),
                (2, 37, L(Boolean(true), L())),
                (5, 3, L(B(128), U4(7))),
                (7, 17, L(A("NOPE"))),
                (2, 31, A(DateTime.Now.ToString("yyyyMMddHHmmssff"))),
                // Last, it takes the equipment offline
                (1, 15, null),
            })
            {
                var reply = await _client.Function.Send(new SecsMessage(s, f) { SecsItem = item });
                Assert.That(reply.SecsItem.Format, Is.EqualTo(SecsFormat.Binary), $"S{s}F{f}");
                Assert.That(reply.SecsItem.Count, Is.EqualTo(1), $"S{s}F{f}");
            }
        }
    }
}
