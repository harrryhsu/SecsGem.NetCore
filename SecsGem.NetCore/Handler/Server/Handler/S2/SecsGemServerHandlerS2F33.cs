using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 33)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS2F33 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var reports = Context.Message.SecsItem[1].Items;

            if (reports.Length == 0)
            {
                Context.Kernel.Feature.CollectionReports.Clear();
                foreach (var x in Context.Kernel.Feature.CollectionEvents) x.CollectionReports.Clear();

                await Context.ReplyAsync(B((byte)SECS_RESPONSE.DRACK.Ok));
                return;
            }

            List<CollectionReport> remove = new();
            List<CollectionReport> add = new();

            foreach (var report in reports)
            {
                var id = report[0].ToId();
                var vids = report[1].Items.Select(x => x.ToId()).ToList();
                var existing = Context.Kernel.Feature.CollectionReports.FirstOrDefault(x => x.Id == id);

                if (vids.Count == 0)
                {
                    if (existing == null)
                    {
                        await Context.ReplyAsync(B((byte)SECS_RESPONSE.DRACK.InvalidFormat));
                        return;
                    }
                    else
                    {
                        remove.Add(existing);
                    }
                }
                else
                {
                    if (existing != null || add.Any(x => x.Id == id))
                    {
                        await Context.ReplyAsync(B((byte)SECS_RESPONSE.DRACK.AlreadyDefined));
                        return;
                    }
                    else if (vids.Any(x => Context.Kernel.Feature.FindVariable(x) == null))
                    {
                        await Context.ReplyAsync(B((byte)SECS_RESPONSE.DRACK.InvalidVid));
                        return;
                    }
                    else
                    {
                        add.Add(new CollectionReport
                        {
                            Id = id,
                            Variables = vids.Select(x => Context.Kernel.Feature.FindVariable(x)).ToList()
                        });
                    }
                }
            }

            remove.ForEach(x =>
            {
                Context.Kernel.Feature.CollectionReports.Remove(x);
                foreach (var ce in Context.Kernel.Feature.CollectionEvents) ce.CollectionReports.RemoveAll(y => y.Id == x.Id);
            });

            add.ForEach(x =>
            {
                Context.Kernel.Feature.CollectionReports.Add(x);
            });

            await Context.ReplyAsync(B((byte)SECS_RESPONSE.DRACK.Ok));
        }
    }
}