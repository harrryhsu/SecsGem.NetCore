using SecsGem.NetCore.Test.Helper;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Test.Test
{
    public class CollectionEventTest : SecsGemTestBase
    {
        private ICollectionEvent CE => _server.Feature.CollectionEvents[0];

        public override async Task Setup()
        {
            await base.Setup();

            var ce = new CollectionEvent
            {
                Id = 1,
                Enabled = true,
                Name = "Test",
                CollectionReports = new List<CollectionReport>
                {
                    new() {
                        Id = 2,
                        Variables = new List<Variable>
                        {
                            new DataVariable {
                                Id = "Test1",
                                Name = "Test1",
                                Unit = "/g",
                                Value = "101"
                            }
                        }
                    },
                     new() {
                        Id = 3,
                        Variables = new List<Variable>
                        {
                            new DataVariable {
                                Id = "Test2",
                                Name = "Test2",
                                Unit = "/t",
                                Value = "102"
                            }
                        }
                    }
                }
            };
            _server.Feature.Edit(f => f.CollectionEvents.Add(ce));
            _server.Feature.Edit(f => f.CollectionReports.AddRange(ce.CollectionReports));
            _server.Feature.Edit(f => f.DataVariables.AddRange(ce.CollectionReports.SelectMany(x => x.Variables).OfType<DataVariable>()));
        }

        [Test]
        public async Task Get_Collection_Event_Detail()
        {
            var ces = await _client.Function.S1F23CollectionEventNamelistRequest();
            Assert.Multiple(() =>
            {
                Assert.That(ces.Count(), Is.EqualTo(1));

                var fce = ces.First();
                Assert.That(fce.CollectionReports, Has.Count.EqualTo(1));
                Assert.That(fce.Id, Is.EqualTo(CE.Id));
                Assert.That(fce.Name, Is.EqualTo(CE.Name));

                var fcr = fce.CollectionReports.First();
                Assert.That(fcr.Variables, Has.Count.EqualTo(2));

                var sdvs = CE.CollectionReports.SelectMany(x => x.Variables).ToList();
                for (var i = 0; i < 2; i++)
                {
                    var dv = fcr.Variables[i];
                    var sdv = sdvs[i];

                    Assert.That(dv.Id, Is.EqualTo(sdv.Id));
                }
            });
        }

        [Test]
        public async Task Get_Collection_Event_Detail_Invalid_Id()
        {
            var ces = await _client.Function.S1F23CollectionEventNamelistRequest(new SecsId[] { 2 });
            Assert.Multiple(() =>
            {
                Assert.That(ces.Count(), Is.EqualTo(1));

                var fce = ces.First();
                Assert.That(fce.CollectionReports.SelectMany(x => x.Variables).Count(), Is.EqualTo(0));
                Assert.That(fce.Id, Is.EqualTo((SecsId)2));
                Assert.That(fce.Name, Is.EqualTo(string.Empty));
            });
        }

        [Test]
        public async Task Get_Collection_Event_Link()
        {
            var ceLinks = await _client.Function.S2F55RequestEventReportLinks();
            Assert.That(ceLinks.Count(), Is.EqualTo(1));

            var fce = ceLinks.First();
            Assert.That(fce.CollectionReports.Count, Is.EqualTo(2));

            Assert.Multiple(() =>
            {
                Assert.That(fce.Id, Is.EqualTo(CE.Id));
                Assert.That(fce.Name, Is.EqualTo(CE.Name));

                for (var i = 0; i < 2; i++)
                {
                    Assert.That(fce.CollectionReports[i].Id, Is.EqualTo(CE.CollectionReports[i].Id));
                }
            });
        }

        [Test]
        public async Task Get_Collection_Event_Link_Invalid_Id()
        {
            var ceLinks = await _client.Function.S2F55RequestEventReportLinks(new SecsId[] { 2 });

            Assert.Multiple(() =>
            {
                Assert.That(ceLinks.Count(), Is.EqualTo(1));

                var fce = ceLinks.First();
                Assert.That(fce.CollectionReports, Is.Empty);
            });
        }

        [Test]
        public async Task Get_Collection_Report_Detail()
        {
            var crs = await _client.Function.S2F53RequestReportDefinitions();
            Assert.That(crs.Count(), Is.EqualTo(2));

            var scrs = CE.CollectionReports.ToList();
            for (var i = 0; i < 2; i++)
            {
                var cr = crs.ElementAt(i);
                var scr = scrs[i];

                Assert.That(cr.Id, Is.EqualTo(scr.Id));
                Assert.That(cr.Variables, Has.Count.EqualTo(scr.Variables.Count));

                for (var j = 0; j < cr.Variables.Count; j++)
                {
                    Assert.That(cr.Variables[j].Id, Is.EqualTo(scr.Variables[j].Id));
                }
            }
        }

        [Test]
        public async Task Get_Collection_Report_Detail_Invalid_Id()
        {
            var crs = await _client.Function.S2F53RequestReportDefinitions(new SecsId[] { 5 });

            Assert.Multiple(() =>
            {
                Assert.That(crs.Count(), Is.EqualTo(1));

                var fcr = crs.First();
                Assert.That(fcr.Variables, Is.Empty);
            });
        }

        [Test]
        public async Task Get_Enabled_Collection_Event()
        {
            var ces = await _client.Function.S2F57RequestEnabledEvents();
            Assert.That(ces.Count, Is.EqualTo(1));
            Assert.That(ces.First(), Is.EqualTo((SecsId)1));

            _server.Feature.Edit(f => f.CollectionEvents.First().Enabled = false);
            ces = await _client.Function.S2F57RequestEnabledEvents();
            Assert.That(ces.Count, Is.EqualTo(0));
        }

        [Test]
        public async Task Collection_Event_Report_Define()
        {
            var ack = await _client.Function.S2F33DefineReport(1, new List<CollectionReport>() {
                new() {
                    Id = 2,
                    Variables = new()
                    {
                        new DataVariable
                        {
                            Id = "Test1"
                        }
                    }
                }
            });
            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.DRACK.AlreadyDefined));

            ack = await _client.Function.S2F33DefineReport(1, new List<CollectionReport>() {
                new() {
                    Id = 1,
                    Variables = new()
                    {
                        new DataVariable
                        {
                            Id = "Test3"
                        }
                    }
                }
            });
            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.DRACK.InvalidVid));

            ack = await _client.Function.S2F33DefineReport(1, new List<CollectionReport>() {
                new() {
                    Id = 1,
                    Variables = new()
                    {
                    }
                }
            });
            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.DRACK.InvalidFormat));

            ack = await _client.Function.S2F33DefineReport(1, new List<CollectionReport>() {
                new() {
                    Id = 1,
                    Variables = new()
                    {
                         new DataVariable
                        {
                            Id = "Test1"
                        }
                    }
                }
            });
            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.DRACK.Ok));
            Assert.That(_server.Feature.CollectionReports.Count, Is.EqualTo(3));
            var nrp = _server.Feature.CollectionReports.FirstOrDefault(x => x.Id == 1);
            Assert.That(nrp, Is.Not.Null);
            Assert.That(nrp.Variables, Has.Count.EqualTo(1));
            var ndv = nrp.Variables.First();
            Assert.That(ndv.Id, Is.EqualTo((SecsId)"Test1"));
        }

        [Test]
        public async Task Collection_Event_Report_Link()
        {
            await _client.Function.S2F33DefineReport(1, new List<CollectionReport>() {
                new() {
                    Id = 1,
                    Variables = new()
                    {
                         new DataVariable
                        {
                            Id = "Test1"
                        }
                    }
                }
            });

            var ack = await _client.Function.S2F35LinkEventReport(1, new List<CollectionEvent> {
                new() {
                    Id = 2,
                    CollectionReports = new List<CollectionReport>
                    {
                        new() {
                            Id = 1,
                        }
                    }
                }
            });
            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.LRACK.OneOrMoreCeidInvalid));

            ack = await _client.Function.S2F35LinkEventReport(1, new List<CollectionEvent> {
                new() {
                    Id = 1,
                    CollectionReports = new List<CollectionReport>
                    {
                        new() {
                            Id = 10,
                        }
                    }
                }
            });
            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.LRACK.OneOrMoreRptidInvalid));

            ack = await _client.Function.S2F35LinkEventReport(1, new List<CollectionEvent> {
                new() {
                    Id = 1,
                    CollectionReports = new List<CollectionReport>
                    {
                        new() {
                            Id = 2,
                        }
                    }
                }
            });
            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.LRACK.OneOrMoreCeidAlreadyDefined));

            ack = await _client.Function.S2F35LinkEventReport(1, new List<CollectionEvent> {
                new() {
                    Id = 1,
                    CollectionReports = new List<CollectionReport>
                    {
                        new() {
                            Id = 1,
                        }
                    }
                }
            });
            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.LRACK.Ok));

            var sce = _server.Feature.CollectionEvents.First();
            Assert.That(sce.CollectionReports, Has.Count.EqualTo(3));
            var srp = sce.CollectionReports.FirstOrDefault(x => x.Id == 1);
            Assert.That(srp, Is.Not.Null);
            Assert.That(srp.Variables, Has.Count.EqualTo(1));
            var sdv = srp.Variables.First();
            Assert.That(sdv.Id, Is.EqualTo((SecsId)"Test1"));
        }

        [Test]
        public async Task Collection_Event_Send()
        {
            CollectionEvent ce = null;
            _client.Host = new FakeHost { OnEvent = x => ce = x };

            _server.Equipment = new FakeEquipment
            {
                OnRead = variables =>
                {
                    foreach (var x in variables) x.Value = x.Name + " Value";
                }
            };

            await _server.Function.S6F11EventReportSend(1);

            Assert.That(ce, Is.Not.Null);
            Assert.That(ce.CollectionReports, Has.Count.EqualTo(2));

            var sdvs = CE.CollectionReports.SelectMany(x => x.Variables).Cast<DataVariable>().ToList();

            ce.CollectionReports.ForEach(rp =>
            {
                Assert.That(rp.Variables, Has.Count.EqualTo(1));
                var dv = rp.Variables.First();
                var sdv = sdvs[0];
                sdvs.RemoveAt(0);
                Assert.That(dv.Value, Is.EqualTo(sdv.Name + " Value"));
            });
        }

        [Test]
        public async Task Enable_Disable_Collection_Event()
        {
            _server.Feature.Edit(f => f.CollectionEvents.Add(new CollectionEvent { Id = 2, Enabled = true }));

            Assert.That(await _client.Function.S2F37EnableDisableEventReport(false, new SecsId[] { 1 }), Is.True);
            Assert.That(await _client.Function.S2F57RequestEnabledEvents(), Is.EqualTo(new SecsId[] { 2 }));

            // An unknown id rejects the whole request
            Assert.That(await _client.Function.S2F37EnableDisableEventReport(true, new SecsId[] { 1, 99 }), Is.False);
            Assert.That(CE.Enabled, Is.False);

            // No id means every event
            Assert.That(await _client.Function.S2F37EnableDisableEventReport(true, Array.Empty<SecsId>()), Is.True);
            Assert.That(_server.Feature.CollectionEvents.All(x => x.Enabled), Is.True);
        }

        [Test]
        public async Task Disabled_Collection_Event_Is_Not_Sent()
        {
            var received = 0;
            _client.Host = new FakeHost { OnEvent = _ => received++ };

            await _client.Function.S2F37EnableDisableEventReport(false, new SecsId[] { 1 });
            await _server.Function.S6F11EventReportSend(1);
            Assert.That(received, Is.EqualTo(0));

            await _client.Function.S2F37EnableDisableEventReport(true, new SecsId[] { 1 });
            await _server.Function.S6F11EventReportSend(1);
            Assert.That(received, Is.EqualTo(1));
        }

        [Test]
        public async Task Deleted_Report_Is_Unlinked()
        {
            var ack = await _client.Function.S2F33DefineReport(1, new[] { new CollectionReport { Id = 2 } });

            Assert.That(ack, Is.EqualTo(SECS_RESPONSE.DRACK.Ok));
            Assert.That(_server.Feature.CollectionReports.Select(x => x.Id), Is.EqualTo(new SecsId[] { 3 }));
            Assert.That(CE.CollectionReports.Select(x => x.Id), Is.EqualTo(new SecsId[] { 3 }));
        }

        [Test]
        public async Task Report_With_Every_Kind_Of_Variable()
        {
            _server.Feature.Edit(f => f.StatusVariables.Add(new StatusVariable { Id = 10 }));
            _server.Feature.Edit(f => f.EquipmentConstants.Add(new EquipmentConstant { Id = 20, Value = 50 }));
            _server.Equipment = new FakeEquipment
            {
                OnRead = variables =>
                {
                    foreach (var x in variables.OfType<StatusVariable>()) x.Value = 1.5;
                }
            };

            var report = new CollectionReport { Id = "MIX", Variables = new() { new() { Id = 20 }, new() { Id = "Test1" }, new() { Id = 10 } } };
            Assert.That(await _client.Function.S2F33DefineReport(1, new[] { report }), Is.EqualTo(SECS_RESPONSE.DRACK.Ok));
            await _client.Function.S2F35LinkEventReport(1, Array.Empty<CollectionEvent>());
            Assert.That(await _client.Function.S2F35LinkEventReport(1, new[] { new CollectionEvent { Id = 1, CollectionReports = new() { report } } }), Is.EqualTo(SECS_RESPONSE.LRACK.Ok));

            var definition = (await _client.Function.S2F53RequestReportDefinitions(new SecsId[] { "MIX" })).Single();
            Assert.That(definition.Variables.Select(x => x.Id), Is.EqualTo(new SecsId[] { 20, "Test1", 10 }));

            CollectionEvent received = null;
            _client.Host = new FakeHost { OnEvent = x => received = x };
            await _server.Function.S6F11EventReportSend(1);
            var got = received.CollectionReports.Single();
            Assert.That(got.Id, Is.EqualTo((SecsId)"MIX"));
            Assert.That(got.Variables.Select(x => x.Value), Is.EqualTo(new object[] { 50, "101", 1.5 }));
            Assert.That(got.Variables.Select(x => x.Id), Is.EqualTo(new SecsId[] { 20, "Test1", 10 }));

            // Defined by someone else, known again after asking
            _client.Reports.Clear();
            await _server.Function.S6F11EventReportSend(1);
            Assert.That(received.CollectionReports.Single().Variables.All(x => x.Id.IsEmpty));
            await _client.Function.S2F53RequestReportDefinitions();
            await _server.Function.S6F11EventReportSend(1);
            Assert.That(received.CollectionReports.Single().Variables.Select(x => x.Id), Is.EqualTo(new SecsId[] { 20, "Test1", 10 }));

            // S1F23 only lists the data variables
            var names = (await _client.Function.S1F23CollectionEventNamelistRequest()).Single();
            Assert.That(names.CollectionReports.SelectMany(x => x.Variables).Select(x => x.Id), Is.EqualTo(new SecsId[] { "Test1" }));
        }

        [Test]
        public async Task Same_New_Report_Twice_In_One_Message()
        {
            var report = new CollectionReport { Id = 9, Variables = new() { new() { Id = "Test1" } } };
            Assert.That(await _client.Function.S2F33DefineReport(1, new[] { report, report }), Is.EqualTo(SECS_RESPONSE.DRACK.AlreadyDefined));
            Assert.That(_server.Feature.CollectionReports.Select(x => x.Id), Is.EqualTo(new SecsId[] { 2, 3 }));
        }

        /// <summary>
        /// The host changes reports and links while the equipment sends events and the other way around
        /// </summary>
        [Test]
        public async Task Reports_Change_While_Events_Are_Sent()
        {
            var errors = new System.Collections.Concurrent.ConcurrentQueue<string>();
            _server.Equipment = new FakeEquipment { OnError = x => errors.Enqueue(x.ToString()) };
            _client.Host = new FakeHost
            {
                OnEvent = x =>
                {
                    // Either all of it or nothing
                    var ids = string.Join(",", x.CollectionReports.Select(y => y.Id));
                    if (ids is not ("" or "2,3" or "50,51,52")) errors.Enqueue("Reports " + ids);
                }
            };

            var done = false;
            var senders = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
            {
                while (!Volatile.Read(ref done)) await _server.Function.S6F11EventReportSend(1);
            })).ToList();
            var readers = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
            {
                while (!Volatile.Read(ref done))
                {
                    await _client.Function.S2F55RequestEventReportLinks();
                    foreach (var x in _server.Feature.CollectionEvents.SelectMany(x => x.CollectionReports)) _ = x.Variables.Count;
                }
            })).ToList();

            var reports = new uint[] { 50, 51, 52 }.Select(x => new CollectionReport { Id = x, Variables = new() { new() { Id = "Test1" } } }).ToList();
            for (var i = 0; i < 200; i++)
            {
                await _client.Function.S2F33DefineReport(1, Array.Empty<CollectionReport>());
                Assert.That(await _client.Function.S2F33DefineReport(1, reports), Is.EqualTo(SECS_RESPONSE.DRACK.Ok));
                Assert.That(await _client.Function.S2F35LinkEventReport(1, new[] { new CollectionEvent { Id = 1, CollectionReports = reports } }), Is.EqualTo(SECS_RESPONSE.LRACK.Ok));
            }
            Volatile.Write(ref done, true);
            await Task.WhenAll(senders.Concat(readers));
            Assert.That(errors, Is.Empty);
        }
    }
}
