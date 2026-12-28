using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Test.Helper;

namespace SecsGem.NetCore.Test.Test
{
    /// <summary>
    /// Everything that changes Feature either happens completely or not at all
    /// </summary>
    public class TransactionTest : SecsGemTestBase
    {
        private FakeEquipment _equipment;

        public override async Task Setup()
        {
            await base.Setup();
            _server.Equipment = _equipment = new FakeEquipment();
            _server.Feature.Edit(Fill);
        }

        private static void Fill(SecsGemServerFeature f)
        {
            f.Device.Model = "Tool";
            f.Device.Revision = "1";
            f.StatusVariables.Add(new StatusVariable { Id = 1, Name = "Temp", Value = 20 });
            f.DataVariables.Add(new DataVariable { Id = 2, Name = "Lot", Value = "A" });
            f.EquipmentConstants.Add(new EquipmentConstant { Id = 3, Name = "Speed", Value = 50, Min = 0, Max = 100 });
            f.EquipmentConstants.Add(new EquipmentConstant { Id = 4, Name = "Power", Value = 5 });
            f.CollectionReports.Add(new CollectionReport { Id = 10, Variables = new() { f.StatusVariables[0] } });
            f.CollectionReports.Add(new CollectionReport { Id = 11, Variables = new() { f.DataVariables[0] } });
            f.CollectionEvents.Add(new CollectionEvent { Id = 20, Name = "Started", CollectionReports = new() { 10 } });
            f.CollectionEvents.Add(new CollectionEvent { Id = 21, Name = "Stopped" });
            f.Alarms.Add(new Alarm { Id = 30, Description = "Hot" });
            f.Commands.Add(new Command { Name = "START" });
            f.Terminals.Add(new Terminal { Id = 1, Name = "Main" });
            f.ProcessPrograms.Add(new ProcessProgram { Id = "P1", Body = new byte[] { 1 } });
            f.ProcessPrograms.Add(new ProcessProgram { Id = "P2", Body = new byte[] { 2 } });
        }

        /// <summary>
        /// Everything the equipment has as text, one line per item
        /// </summary>
        private static string[] Dump(FeatureStore store)
        {
            var f = store.Current;
            return new[] { $"device {f.Device.Model} {f.Device.Revision}", $"process {f.Device.ProcessState} {f.Device.PreviousProcessState}" }
                .Concat(f.StatusVariables.Concat<Variable>(f.DataVariables).Concat(f.EquipmentConstants).Select(x => $"variable {x.Id} {x.Name} {x.Value}"))
                .Concat(f.CollectionReports.Select(x => $"report {x.Id} [{string.Join(",", x.Variables.Select(y => $"{y.Id}={y.Value}"))}]"))
                .Concat(f.CollectionEvents.Select(x => $"event {x.Id} {x.Name} {x.Enabled} [{string.Join(",", x.CollectionReports)}]"))
                .Concat(f.Alarms.Select(x => $"alarm {x.Id} {x.Description} {x.Enabled} {x.Active}"))
                .Concat(f.Commands.Select(x => $"command {x.Name} {x.Description}"))
                .Concat(f.Terminals.Select(x => $"terminal {x.Id} {x.Name}"))
                .Concat(f.ProcessPrograms.Select(x => $"program {x.Id} {string.Join(",", x.Body)}"))
                .ToArray();
        }

        /// <param name="expected">Lines that are gone (-) and new (+)</param>
        private void AssertChanged(string[] before, params string[] expected)
        {
            var after = Dump(_server.Feature);
            Assert.That(before.Except(after).Select(x => "-" + x).Concat(after.Except(before).Select(x => "+" + x)), Is.EquivalentTo(expected));
            Assert.That(after, Has.Length.EqualTo(before.Length + expected.Sum(x => x[0] == '+' ? 1 : -1)));
        }

        #region Edit

        private static TestCaseData Change(string name, Action<SecsGemServerFeature> change, params string[] expected) => new TestCaseData(change, expected).SetArgDisplayNames(name);

        private static readonly TestCaseData[] _changes =
        {
            Change("Device", f => f.Device.Model = "New", "-device Tool 1", "+device New 1"),
            Change("Process state", f => f.Device.ProcessState = 7, "-process 0 0", "+process 7 0"),
            Change("Value of a variable and its report", f => f.StatusVariables[0].Value = 25, "-variable 1 Temp 20", "+variable 1 Temp 25", "-report 10 [1=20]", "+report 10 [1=25]"),
            Change("Add status variable", f => f.StatusVariables.Add(new StatusVariable { Id = 5, Name = "X" }), "+variable 5 X "),
            Change("Replace status variable", f => f.StatusVariables[0] = new StatusVariable { Id = 1, Name = "T", Value = 1 }, "-variable 1 Temp 20", "+variable 1 T 1", "-report 10 [1=20]", "+report 10 [1=1]"),
            Change("Add data variable", f => f.DataVariables.Add(new DataVariable { Id = 5, Name = "X" }), "+variable 5 X "),
            Change("Change constant", f => f.EquipmentConstants[0].Value = 60, "-variable 3 Speed 50", "+variable 3 Speed 60"),
            Change("Remove constant", f => f.EquipmentConstants.RemoveAt(1), "-variable 4 Power 5"),
            Change("Change report", f => f.CollectionReports[1].Variables.Add(f.StatusVariables[0]), "-report 11 [2=A]", "+report 11 [2=A,1=20]"),
            Change("Remove report", f => f.CollectionReports.RemoveAt(1), "-report 11 [2=A]"),
            Change("Enable event", f => f.CollectionEvents[0].Enabled = true, "-event 20 Started False [10]", "+event 20 Started True [10]"),
            Change("Link report", f => f.CollectionEvents[1].CollectionReports.Add(11), "-event 21 Stopped False []", "+event 21 Stopped False [11]"),
            Change("Unlink reports", f => f.CollectionEvents[0].CollectionReports.Clear(), "-event 20 Started False [10]", "+event 20 Started False []"),
            Change("Change alarm", f => f.Alarms[0].Enabled = true, "-alarm 30 Hot False False", "+alarm 30 Hot True False"),
            Change("Remove alarm", f => f.Alarms.Clear(), "-alarm 30 Hot False False"),
            Change("Change command", f => f.Commands[0].Description = "Go", "-command START ", "+command START Go"),
            Change("Add command", f => f.Commands.Add(new Command { Name = "STOP" }), "+command STOP "),
            Change("Change terminal", f => f.Terminals[0].Name = "Side", "-terminal 1 Main", "+terminal 1 Side"),
            Change("Remove terminal", f => f.Terminals.Clear(), "-terminal 1 Main"),
            Change("Change process program", f => f.ProcessPrograms[0].Body = new byte[] { 9 }, "-program P1 1", "+program P1 9"),
            Change("Remove process program", f => f.ProcessPrograms.RemoveAt(0), "-program P1 1"),
        };

        [TestCaseSource(nameof(_changes))]
        public void Edit_Commits(Action<SecsGemServerFeature> change, string[] expected)
        {
            var before = Dump(_server.Feature);
            _server.Feature.Edit(f =>
            {
                change(f);
                // Nobody sees it before the end
                AssertChanged(before);
            });
            AssertChanged(before, expected);
        }

        [TestCaseSource(nameof(_changes))]
        public void Edit_Rolls_Back(Action<SecsGemServerFeature> change, string[] _)
        {
            var before = Dump(_server.Feature);
            var error = new Exception("Bug");
            Assert.That(Assert.Throws<Exception>(() => _server.Feature.Edit(f =>
            {
                change(f);
                if (f != null) throw error;
            })), Is.SameAs(error));
            AssertChanged(before);
        }

        [TestCaseSource(nameof(_changes))]
        public void Invalid_Edit_Rolls_Back(Action<SecsGemServerFeature> change, string[] _)
        {
            var before = Dump(_server.Feature);
            // Found by the callback itself
            Assert.Throws<ArgumentException>(() => _server.Feature.Edit(f =>
            {
                change(f);
                f.StatusVariables.Add(new StatusVariable { Id = 2 });
            }));
            AssertChanged(before);
            // Only found when it is committed
            Assert.That(() => _server.Feature.Edit(f =>
            {
                change(f);
                f.CollectionReports[0].Variables.Add(null);
            }), Throws.Exception);
            AssertChanged(before);
        }

        #endregion

        #region Messages of the host

        private static Item Report(uint id, params uint[] variables) => Item.L(Item.U4(id), Item.L(variables.Select(x => Item.U4(x)).ToArray()));

        private static Item Constant(uint id, int value) => Item.L(Item.U4(id), Item.I4(value));

        private static TestCaseData Message(string name, byte s, byte f, Item item, byte ack, params string[] expected) => new TestCaseData(s, f, item, ack, expected).SetArgDisplayNames(name);

        // The first part of every refused one is valid on its own
        private static readonly TestCaseData[] _messages =
        {
            Message("S2F33 define", 2, 33, Item.L(Item.U4(0), Item.L(Report(12, 1), Report(13, 2, 3))), 0, "+report 12 [1=20]", "+report 13 [2=A,3=50]"),
            Message("S2F33 delete", 2, 33, Item.L(Item.U4(0), Item.L(Report(10))), 0, "-report 10 [1=20]", "-event 20 Started False [10]", "+event 20 Started False []"),
            Message("S2F33 delete all", 2, 33, Item.L(Item.U4(0), Item.L()), 0, "-report 10 [1=20]", "-report 11 [2=A]", "-event 20 Started False [10]", "+event 20 Started False []"),
            Message("S2F33 delete, then unknown variable", 2, 33, Item.L(Item.U4(0), Item.L(Report(10), Report(12, 99))), (byte)SECS_RESPONSE.DRACK.InvalidVid),
            Message("S2F33 define, then already defined", 2, 33, Item.L(Item.U4(0), Item.L(Report(12, 1), Report(11, 1))), (byte)SECS_RESPONSE.DRACK.AlreadyDefined),
            Message("S2F33 delete, then delete unknown", 2, 33, Item.L(Item.U4(0), Item.L(Report(10), Report(99))), (byte)SECS_RESPONSE.DRACK.InvalidFormat),

            Message("S2F35 link", 2, 35, Item.L(Item.U4(0), Item.L(Report(20, 11), Report(21, 10, 11))), 0, "-event 20 Started False [10]", "+event 20 Started False [10,11]", "-event 21 Stopped False []", "+event 21 Stopped False [10,11]"),
            Message("S2F35 unlink", 2, 35, Item.L(Item.U4(0), Item.L(Report(20))), 0, "-event 20 Started False [10]", "+event 20 Started False []"),
            Message("S2F35 unlink all", 2, 35, Item.L(Item.U4(0), Item.L()), 0, "-event 20 Started False [10]", "+event 20 Started False []"),
            Message("S2F35 unlink, then unknown event", 2, 35, Item.L(Item.U4(0), Item.L(Report(20), Report(99, 10))), (byte)SECS_RESPONSE.LRACK.OneOrMoreCeidInvalid),
            Message("S2F35 link, then unknown report", 2, 35, Item.L(Item.U4(0), Item.L(Report(21, 10), Report(20, 99))), (byte)SECS_RESPONSE.LRACK.OneOrMoreRptidInvalid),
            Message("S2F35 link, then already linked", 2, 35, Item.L(Item.U4(0), Item.L(Report(21, 10), Report(20, 10))), (byte)SECS_RESPONSE.LRACK.OneOrMoreCeidAlreadyDefined),
            Message("S2F35 same report twice in one link", 2, 35, Item.L(Item.U4(0), Item.L(Report(21, 10, 10))), (byte)SECS_RESPONSE.LRACK.OneOrMoreCeidAlreadyDefined),
            Message("S2F35 link, then same link again", 2, 35, Item.L(Item.U4(0), Item.L(Report(21, 10), Report(21, 10))), (byte)SECS_RESPONSE.LRACK.OneOrMoreCeidAlreadyDefined),

            Message("S2F37 enable", 2, 37, Item.L(Item.Boolean(true), Item.L(Item.U4(20))), 0, "-event 20 Started False [10]", "+event 20 Started True [10]"),
            Message("S2F37 enable all", 2, 37, Item.L(Item.Boolean(true), Item.L()), 0, "-event 20 Started False [10]", "+event 20 Started True [10]", "-event 21 Stopped False []", "+event 21 Stopped True []"),
            Message("S2F37 enable, then unknown event", 2, 37, Item.L(Item.Boolean(true), Item.L(Item.U4(20), Item.U4(99))), 1),

            Message("S5F3 enable", 5, 3, Item.L(Item.B(128), Item.U4(30)), 0, "-alarm 30 Hot False False", "+alarm 30 Hot True False"),
            Message("S5F3 unknown", 5, 3, Item.L(Item.B(128), Item.U4(99)), 1),

            Message("S2F15 set", 2, 15, Item.L(Constant(3, 60), Constant(4, 6)), 0, "-variable 3 Speed 50", "+variable 3 Speed 60", "-variable 4 Power 5", "+variable 4 Power 6"),
            Message("S2F15 set, then unknown constant", 2, 15, Item.L(Constant(3, 60), Constant(99, 1)), (byte)SECS_RESPONSE.EAC.OneOrMoreConstantDoNotExist),
            Message("S2F15 set, then out of range", 2, 15, Item.L(Constant(4, 6), Constant(3, 101)), (byte)SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange),

            Message("S7F3 change", 7, 3, Item.L(Item.A("P1"), Item.B(9)), 0, "-program P1 1", "+program P1 9"),
            Message("S7F3 new", 7, 3, Item.L(Item.A("P9"), Item.B(9)), 0, "+program P9 9"),
            Message("S7F17 delete", 7, 17, Item.L(Item.A("P1")), 0, "-program P1 1"),
            Message("S7F17 delete all", 7, 17, Item.L(), 0, "-program P1 1", "-program P2 2"),
            Message("S7F17 delete, then unknown", 7, 17, Item.L(Item.A("P1"), Item.A("P9")), (byte)SECS_RESPONSE.ACKC7.PPIDNotFound),
        };

        [TestCaseSource(nameof(_messages))]
        public async Task Message_Commits_Or_Changes_Nothing(byte s, byte f, Item item, byte ack, string[] expected)
        {
            var before = Dump(_server.Feature);
            var reply = await _client.Function.Send(new SecsMessage(s, f) { SecsItem = item });
            Assert.That(reply.SecsItem.FirstValue<byte>(), Is.EqualTo(ack));
            AssertChanged(before, expected);
        }

        private static readonly TestCaseData[] _malformed =
        {
            Message("S2F33", 2, 33, Item.L(Item.U4(0), Item.L(Report(10), Item.L(Item.U4(12)))), 0),
            Message("S2F35", 2, 35, Item.L(Item.U4(0), Item.L(Report(20), Item.L(Item.U4(21)))), 0),
            Message("S2F37", 2, 37, Item.L(Item.Boolean(true), Item.L(Item.U4(20), Item.F8(1))), 0),
            Message("S5F3", 5, 3, Item.L(Item.B(128), Item.F8(1)), 0),
            Message("S2F15", 2, 15, Item.L(Constant(3, 60), Item.L(Item.U4(4))), 0),
            Message("S7F3", 7, 3, Item.L(Item.A("P1")), 0),
            Message("S7F17", 7, 17, Item.L(Item.A("P1"), Item.L(Item.L())), 0),
        };

        [TestCaseSource(nameof(_malformed))]
        public async Task Malformed_Message_Changes_Nothing(byte s, byte f, Item item, byte _, string[] expected)
        {
            var before = Dump(_server.Feature);
            var ex = await AssertEx.ThrowAsync<SecsGemTransactionException>(() => _client.Function.Send(new SecsMessage(s, f) { SecsItem = item }));
            Assert.That((ex.SecsMessage.S, ex.SecsMessage.F), Is.EqualTo((9, (byte)HsmsErrorCode.IllegalData)));
            AssertChanged(before, expected);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Refused_By_The_Equipment_Changes_Nothing(bool crash)
        {
            var before = Dump(_server.Feature);
            var asked = 0;
            _equipment.OnConstants = constants =>
            {
                asked++;
                foreach (var x in constants) x.Value = 1;
                return crash ? throw new Exception("PLC") : SECS_RESPONSE.EAC.Busy;
            };
            _equipment.OnProgram = (program, _) =>
            {
                asked++;
                program.Body = Array.Empty<byte>();
                return crash ? throw new Exception("Disk") : SECS_RESPONSE.ACKC7.PermissionNotGranted;
            };

            foreach (var (s, f, item) in new (byte, byte, Item)[]
            {
                (2, 15, Item.L(Constant(3, 60), Constant(4, 6))),
                (7, 3, Item.L(Item.A("P1"), Item.B(9))),
                (7, 17, Item.L(Item.A("P1"))),
            })
            {
                var reply = await _client.Function.Send(new SecsMessage(s, f) { SecsItem = item });
                Assert.That(reply.SecsItem.FirstValue<byte>(), Is.Not.EqualTo(0), $"S{s}F{f}");
                AssertChanged(before);
            }
            Assert.That(asked, Is.EqualTo(3));
        }

        /// <summary>
        /// The equipment already deleted the first one, so that one can not come back
        /// </summary>
        [Test]
        public async Task Delete_Stops_At_The_First_Refusal()
        {
            var before = Dump(_server.Feature);
            _equipment.OnProgram = (program, _) => program.Id == "P2" ? SECS_RESPONSE.ACKC7.PermissionNotGranted : SECS_RESPONSE.ACKC7.Accept;
            var reply = await _client.Function.Send(new SecsMessage(7, 17) { SecsItem = Item.L() });
            Assert.That(reply.SecsItem.FirstValue<byte>(), Is.EqualTo((byte)SECS_RESPONSE.ACKC7.PermissionNotGranted));
            AssertChanged(before, "-program P1 1");
        }

        #endregion

        #region Functions of the equipment

        [Test]
        public async Task Functions_Commit_Or_Change_Nothing()
        {
            var before = Dump(_server.Feature);
            await AssertEx.ThrowAsync<SecsGemException>(() => _server.Function.S5F1AlarmReportSend(99));
            Assert.Throws<SecsGemException>(() => _server.Function.SetEquipmentConstant(99, 1));
            Assert.Throws<ArgumentException>(() => _server.Function.SetEquipmentConstant(3, 101));
            AssertChanged(before);

            await _server.Function.S5F1AlarmReportSend(30);
            _server.Function.SetEquipmentConstant(3, 60);
            _server.Function.SetProcessState(4);
            _server.Function.SetProcessState(5);
            AssertChanged(before, "-alarm 30 Hot False False", "+alarm 30 Hot False True", "-variable 3 Speed 50", "+variable 3 Speed 60", "-process 0 0", "+process 5 4");
        }

        [Test]
        public async Task Function_Inside_Of_Edit_Is_Refused()
        {
            var before = Dump(_server.Feature);
            Assert.Throws<InvalidOperationException>(() => _server.Feature.Edit(f =>
            {
                f.Alarms.Clear();
                _server.Function.SetEquipmentConstant(3, 60);
            }));
            AssertChanged(before);
        }

        #endregion
    }
}
