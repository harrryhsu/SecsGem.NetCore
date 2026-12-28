using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 35)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    public class SecsGemServerHandlerS2F35 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var links = Context.Message.SecsItem[1].Items
                .Select(x => (Id: x[0].ToId(), Reports: x[1].Items.Select(y => y.ToId()).ToList()))
                .ToList();

            await Context.ReplyAsync(B((byte)Context.Kernel.Feature.Edit(f => Link(f, links))));
        }

        /// <summary>
        /// Everything is checked before the first change
        /// </summary>
        private static SECS_RESPONSE.LRACK Link(SecsGemServerFeature f, List<(SecsId Id, List<SecsId> Reports)> links)
        {
            if (links.Count == 0)
            {
                foreach (var x in f.CollectionEvents) x.CollectionReports.Clear();
                return SECS_RESPONSE.LRACK.Ok;
            }

            List<(CollectionEvent Event, List<CollectionReport> Reports)> changes = new();
            foreach (var (id, rpids) in links)
            {
                var ce = f.CollectionEvents.FirstOrDefault(x => x.Id == id);
                if (ce == null) return SECS_RESPONSE.LRACK.OneOrMoreCeidInvalid;
                var reports = rpids.Select(x => f.CollectionReports.FirstOrDefault(y => y.Id == x)).ToList();
                if (reports.Contains(null)) return SECS_RESPONSE.LRACK.OneOrMoreRptidInvalid;
                if (ce.CollectionReports.Any(x => rpids.Contains(x.Id))) return SECS_RESPONSE.LRACK.OneOrMoreCeidAlreadyDefined;
                changes.Add((ce, reports));
            }

            foreach (var (ce, reports) in changes)
            {
                // Without reports the links are removed
                if (reports.Count == 0) ce.CollectionReports.Clear();
                else ce.CollectionReports.AddRange(reports);
            }
            return SECS_RESPONSE.LRACK.Ok;
        }
    }
}
