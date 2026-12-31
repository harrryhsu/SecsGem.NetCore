using SecsGem.NetCore.Handler;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler
{
    [SecsGemStream(2, 33)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    public class SecsGemServerHandlerS2F33 : SecsGemServerStreamHandler
    {
        internal const int MaxReports = 1000;

        internal const int MaxVariablesPerReport = 1000;

        public override async Task Execute()
        {
            var reports = Context.Message.Root[1].Items
                .Select(x => (Id: x[0].ToId(), Variables: x[1].Items.Select(y => y.ToId()).ToList()))
                .ToList();

            await Context.ReplyAsync(B((byte)Context.Kernel.Feature.Edit(f => Define(f, reports))));
        }

        /// <summary>
        /// Everything is checked before the first change
        /// </summary>
        private static SecsAck.DRACK Define(SecsGemServerFeature f, List<(SecsId Id, List<SecsId> Variables)> reports)
        {
            if (reports.Count == 0)
            {
                f.CollectionReports.Clear();
                foreach (var x in f.CollectionEvents) x.CollectionReports.Clear();
                return SecsAck.DRACK.Ok;
            }

            List<CollectionReport> remove = new();
            List<CollectionReport> add = new();
            foreach (var (id, vids) in reports)
            {
                var existing = f.CollectionReports.FirstOrDefault(x => x.Id == id);
                if (vids.Count == 0)
                {
                    if (existing == null) return SecsAck.DRACK.InvalidFormat;
                    remove.Add(existing);
                    continue;
                }

                if (existing != null || add.Any(x => x.Id == id)) return SecsAck.DRACK.AlreadyDefined;
                if (vids.Count > MaxVariablesPerReport) return SecsAck.DRACK.OutOfSpace;
                var variables = vids.Select(f.FindVariable).ToList();
                if (variables.Contains(null)) return SecsAck.DRACK.InvalidVid;
                add.Add(new CollectionReport { Id = id, Variables = variables });
            }

            if (f.CollectionReports.Count - remove.Count + add.Count > MaxReports) return SecsAck.DRACK.OutOfSpace;

            foreach (var x in remove)
            {
                f.CollectionReports.Remove(x);
                foreach (var ce in f.CollectionEvents) ce.CollectionReports.Remove(x.Id);
            }
            f.CollectionReports.AddRange(add);
            return SecsAck.DRACK.Ok;
        }
    }
}
