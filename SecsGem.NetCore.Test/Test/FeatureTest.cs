using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Test.Test
{
    public class FeatureTest
    {
        private FeatureStore _feature;

        [SetUp]
        public void Setup()
        {
            _feature = new();
            _feature.Edit(f =>
            {
                f.Device.Model = "Tool";
                f.StatusVariables.Add(new StatusVariable { Id = 1, Name = "Temp", Value = 20 });
                f.DataVariables.Add(new DataVariable { Id = 2 });
                f.EquipmentConstants.Add(new EquipmentConstant { Id = 3, Min = 1, Max = 5, Value = 4 });
                f.CollectionReports.Add(new CollectionReport { Id = 1, Variables = new() { f.StatusVariables[0], f.EquipmentConstants[0] } });
                f.CollectionEvents.Add(new CollectionEvent { Id = 1, CollectionReports = new() { 1 } });
                f.Alarms.Add(new Alarm { Id = 1, Description = "Hot" });
                f.Commands.Add(new Command { Name = "START" });
                f.Terminals.Add(new Terminal { Id = 1 });
                f.ProcessPrograms.Add(new ProcessProgram { Id = "A", Body = new byte[] { 1 } });
            });
        }

        [Test]
        public void Failed_Edit_Changes_Nothing()
        {
            var before = _feature.Current;
            Assert.Throws<ArgumentException>(() => _feature.Edit(f =>
            {
                f.Device.Model = "Other";
                f.StatusVariables[0].Value = 25;
                f.CollectionReports[0].Variables.Clear();
                f.CollectionEvents[0].CollectionReports.Clear();
                f.Alarms[0].Enabled = true;
                f.Commands[0].Name = "STOP";
                f.Terminals.Clear();
                f.ProcessPrograms[0].Body = Array.Empty<byte>();
                f.DataVariables.Add(new DataVariable { Id = 1 });
            }));

            Assert.That(_feature.Current, Is.SameAs(before));
            Assert.That(_feature.Device.Model, Is.EqualTo("Tool"));
            Assert.That(_feature.StatusVariables[0].Value.ToInt32(), Is.EqualTo(20));
            Assert.That(_feature.CollectionReports[0].Variables, Has.Count.EqualTo(2));
            Assert.That(_feature.CollectionEvents[0].CollectionReports, Has.Count.EqualTo(1));
            Assert.That(_feature.Alarms[0].Enabled, Is.False);
            Assert.That(_feature.Commands[0].Name, Is.EqualTo("START"));
            Assert.That(_feature.Terminals, Has.Count.EqualTo(1));
            Assert.That(_feature.ProcessPrograms[0].Body, Has.Count.EqualTo(1));

            // And the next one works
            _feature.Edit(f => f.DataVariables.Add(new DataVariable { Id = 4 }));
            Assert.That(_feature.DataVariables, Has.Count.EqualTo(2));
        }

        [Test]
        public void Links_Follow_The_Item()
        {
            _feature.Edit(f =>
            {
                f.StatusVariables[0].Value = 25;
                // Replaced by one with the same id
                f.EquipmentConstants[0] = new EquipmentConstant { Id = 3, Value = 5 };
            });

            Assert.That(_feature.CollectionEvents[0].CollectionReports, Is.EqualTo(new SecsId[] { 1 }));
            var report = _feature.CollectionReports[0];
            Assert.That(report.Variables[0], Is.SameAs(_feature.StatusVariables[0]));
            Assert.That(report.Variables[1], Is.SameAs(_feature.EquipmentConstants[0]));
            Assert.That(report.Variables.Select(x => x.Value.ToInt32()), Is.EqualTo(new[] { 25, 5 }));
        }

        [Test]
        public void Reader_Keeps_What_It_Got()
        {
            var item = _feature.StatusVariables[0];
            var list = _feature.StatusVariables;
            _feature.Edit(f =>
            {
                f.StatusVariables[0].Value = 25;
                f.StatusVariables.Add(new StatusVariable { Id = 9 });
                // Not there yet
                Assert.That(_feature.StatusVariables[0].Value.ToInt32(), Is.EqualTo(20));
            });
            Assert.That(item.Value.ToInt32(), Is.EqualTo(20));
            Assert.That(list, Has.Count.EqualTo(1));
            Assert.That(_feature.StatusVariables.Select(x => x.Value), Is.EqualTo(new SecsValue[] { 25, default }));
        }

        [Test]
        public void Nothing_Can_Be_Changed_Outside_Of_Edit()
        {
            SecsGemServerFeature kept = null;
            var added = new StatusVariable { Id = 9, Value = 1 };
            var reports = new List<SecsId>();
            _feature.Edit(f =>
            {
                kept = f;
                f.StatusVariables.Add(added);
                f.CollectionEvents.Add(new CollectionEvent { Id = 9, CollectionReports = reports });
            });

            kept.StatusVariables[0].Value = 99;
            kept.Alarms.Clear();
            kept.Device.Model = "Other";
            added.Value = 99;
            reports.Add(5);
            var returned = _feature.Edit(f => f.StatusVariables[0]);
            returned.Value = 99;

            Assert.That(_feature.StatusVariables.Select(x => x.Value.ToInt32()), Is.EqualTo(new[] { 20, 1 }));
            Assert.That(_feature.Alarms, Has.Count.EqualTo(1));
            Assert.That(_feature.Device.Model, Is.EqualTo("Tool"));
            Assert.That(_feature.CollectionEvents[1].CollectionReports, Is.Empty);
        }

        [Test]
        public void Edit_Inside_Of_Edit_Is_Refused()
        {
            _feature.Edit(f =>
            {
                f.StatusVariables[0].Value = 25;
                Assert.Throws<InvalidOperationException>(() => _feature.Edit(x => x.Alarms.Clear()));
            });
            Assert.That(_feature.StatusVariables[0].Value.ToInt32(), Is.EqualTo(25));
            Assert.That(_feature.Alarms, Has.Count.EqualTo(1));
        }

        [Test]
        public void Every_Property_Is_Copied()
        {
            var alarm = new Alarm { Id = 5, Description = "D", Enabled = true, Active = true, Code = 3, SetEventId = 6, ClearEventId = 7 };
            var ec = new EquipmentConstant { Id = 8, Name = "N", Unit = "U", Value = 2, Min = 1, Max = 3, Default = 2, Standard = Enum.GemVariable.Clock };
            var ce = new CollectionEvent { Id = 9, Name = "N", Enabled = true, Standard = Enum.GemEvent.AlarmSet };
            _feature.Edit(f =>
            {
                f.Alarms.Add(alarm);
                f.EquipmentConstants.Add(ec);
                f.CollectionEvents.Add(ce);
                (f.Device.ProcessState, f.Device.PreviousProcessState) = (2, 1);
            });

            static object[] Values(object x) => x.GetType().GetProperties().Where(y => y.PropertyType != typeof(List<CollectionReport>)).Select(y => y.GetValue(x)).ToArray();
            Assert.That(Values(_feature.Current.Alarms[1]), Is.EqualTo(Values(alarm)));
            Assert.That(Values(_feature.Current.EquipmentConstants[1]), Is.EqualTo(Values(ec)));
            Assert.That(Values(_feature.Current.CollectionEvents[1]), Is.EqualTo(Values(ce)));
            Assert.That((_feature.Device.ProcessState, _feature.Device.PreviousProcessState), Is.EqualTo((2, 1)));
        }

        [Test]
        public async Task Edits_At_The_Same_Time_Are_All_Kept()
        {
            var torn = 0;
            using var stop = new CancellationTokenSource();
            var reader = Task.Run(() =>
            {
                while (!stop.IsCancellationRequested)
                {
                    var f = _feature.Current;
                    if (f.StatusVariables[0].Value.ToInt32() - 20 != f.EquipmentConstants[0].Value.ToInt32() - 4) torn++;
                }
            });
            await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
            {
                for (var i = 0; i < 500; i++)
                {
                    _feature.Edit(f =>
                    {
                        f.StatusVariables[0].Value = f.StatusVariables[0].Value.ToInt32() + 1;
                        f.EquipmentConstants[0].Value = f.EquipmentConstants[0].Value.ToInt32() + 1;
                    });
                }
            })));
            stop.Cancel();
            await reader;
            Assert.That(_feature.StatusVariables[0].Value.ToInt32(), Is.EqualTo(4020));
            Assert.That(torn, Is.EqualTo(0));
        }

        [Test]
        public void AddAll_Keeps_The_Own_Ids()
        {
            _feature.Edit(f =>
            {
                f.StatusVariables.Add(GemStandards.StatusVariable(Enum.GemVariable.ControlState, 5));
                f.DataVariables.Add(GemStandards.DataVariable(Enum.GemVariable.AlarmId, 6));
                GemStandards.AddAll(f, 900000);
            });
            Assert.That(_feature.StatusVariables.Count(x => x.Standard == Enum.GemVariable.ControlState), Is.EqualTo(1));
            Assert.That(_feature.IdOf(Enum.GemVariable.ControlState), Is.EqualTo((SecsId)5));
            Assert.That(_feature.IdOf(Enum.GemVariable.Clock), Is.EqualTo((SecsId)900001));
            Assert.That(_feature.CollectionEvents.First(x => x.Standard == Enum.GemEvent.AlarmSet).DataVariables, Is.EqualTo(new SecsId[] { 6 }));
            Assert.Throws<ArgumentException>(() => GemStandards.StatusVariable(Enum.GemVariable.AlarmId, 7));
        }

        [Test]
        public void Constant_Is_Its_Default_Until_Set()
        {
            var ec = new EquipmentConstant { Id = 4, Default = 7 };
            Assert.That(ec.Value.ToInt32(), Is.EqualTo(7));
            ec.Value = 8;
            Assert.That(ec.Value.ToInt32(), Is.EqualTo(8));
            Assert.That(ec.CopyWith(default).Value.ToInt32(), Is.EqualTo(7));
        }
    }
}
