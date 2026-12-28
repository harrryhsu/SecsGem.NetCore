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
                Context.Kernel.Feature.CollectionEvents.ForEach(x => x.CollectionReports.Clear());

                await Context.ReplyAsync(B((byte)SECS_RESPONSE.DRACK.Ok));
                return;
            }

            List<CollectionReport> remove = new();
            List<CollectionReport> add = new();

            foreach (var report in reports)
            {
                var id = report[0].ToUInt();
                var dvIds = report[1].Items.Select(x => x.ToText());
                var existing = Context.Kernel.Feature.CollectionReports.FirstOrDefault(x => x.Id == id);

                if (dvIds.Count() == 0)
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
                    if (existing != null)
                    {
                        await Context.ReplyAsync(B((byte)SECS_RESPONSE.DRACK.AlreadyDefined));
                        return;
                    }
                    else if (dvIds.Any(x => Context.Kernel.Feature.DataVariables.All(y => y.Id != x)))
                    {
                        await Context.ReplyAsync(B((byte)SECS_RESPONSE.DRACK.InvalidVid));
                        return;
                    }
                    else
                    {
                        add.Add(new CollectionReport
                        {
                            Id = id,
                            DataVariables = dvIds.Select(x => Context.Kernel.Feature.DataVariables.First(y => y.Id == x)).ToList()
                        });
                    }
                }
            }

            remove.ForEach(x =>
            {
                Context.Kernel.Feature.CollectionReports.Remove(x);
                Context.Kernel.Feature.CollectionEvents.ForEach(ce => ce.CollectionReports.RemoveAll(y => y.Id == x.Id));
            });

            add.ForEach(x =>
            {
                Context.Kernel.Feature.CollectionReports.Add(x);
            });

            await Context.ReplyAsync(B((byte)SECS_RESPONSE.DRACK.Ok));
        }
    }
}