using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 33)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    public class SecsGemServerHandlerS2F33 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var reports = Context.Message.SecsItem[1].Items
                .Select(x => (Id: x[0].ToId(), Variables: x[1].Items.Select(y => y.ToId()).ToList()))
                .ToList();

            await Context.ReplyAsync(B((byte)Context.Kernel.Feature.Edit(f => Define(f, reports))));
        }

        /// <summary>
        /// Everything is checked before the first change
        /// </summary>
        private static SECS_RESPONSE.DRACK Define(SecsGemServerFeature f, List<(SecsId Id, List<SecsId> Variables)> reports)
        {
            if (reports.Count == 0)
            {
                f.CollectionReports.Clear();
                foreach (var x in f.CollectionEvents) x.CollectionReports.Clear();
                return SECS_RESPONSE.DRACK.Ok;
            }

            List<CollectionReport> remove = new();
            List<CollectionReport> add = new();
            foreach (var (id, vids) in reports)
            {
                var existing = f.CollectionReports.FirstOrDefault(x => x.Id == id);
                if (vids.Count == 0)
                {
                    if (existing == null) return SECS_RESPONSE.DRACK.InvalidFormat;
                    remove.Add(existing);
                    continue;
                }

                if (existing != null || add.Any(x => x.Id == id)) return SECS_RESPONSE.DRACK.AlreadyDefined;
                var variables = vids.Select(f.FindVariable).ToList();
                if (variables.Contains(null)) return SECS_RESPONSE.DRACK.InvalidVid;
                add.Add(new CollectionReport { Id = id, Variables = variables });
            }

            foreach (var x in remove)
            {
                f.CollectionReports.Remove(x);
                foreach (var ce in f.CollectionEvents) ce.CollectionReports.RemoveAll(y => y.Id == x.Id);
            }
            f.CollectionReports.AddRange(add);
            return SECS_RESPONSE.DRACK.Ok;
        }
    }
}
