using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 35)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS2F35 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var dataId = Context.Message.SecsItem[0].FirstValue<uint>();
            var events = Context.Message.SecsItem[1].Items;

            if (events.Length == 0)
            {
                Context.Kernel.Feature.CollectionEvents.ForEach(x => x.CollectionReports.Clear());
                await Context.ReplyAsync(B((byte)SECS_RESPONSE.LRACK.Ok));
                return;
            }

            foreach (var evt in events)
            {
                var id = evt[0].FirstValue<uint>();
                var rpids = evt[1].Items.Select(x => x.FirstValue<uint>());
                var existing = Context.Kernel.Feature.CollectionEvents.FirstOrDefault(x => x.Id == id);

                if (existing == null)
                {
                    await Context.ReplyAsync(B((byte)SECS_RESPONSE.LRACK.OneOrMoreCeidInvalid));
                    return;
                }
                else if (rpids.Any(x => Context.Kernel.Feature.CollectionReports.All(y => y.Id != x)))
                {
                    await Context.ReplyAsync(B((byte)SECS_RESPONSE.LRACK.OneOrMoreRptidInvalid));
                    return;
                }
                else
                {
                    foreach (var rpid in rpids)
                    {
                        var existingReport = existing.CollectionReports.FirstOrDefault(x => x.Id == rpid);
                        if (existingReport != null)
                        {
                            await Context.ReplyAsync(B((byte)SECS_RESPONSE.LRACK.OneOrMoreCeidAlreadyDefined));
                            return;
                        }
                    }
                }
            }

            foreach (var evt in events)
            {
                var id = evt[0].FirstValue<uint>();
                var rpids = evt[1].Items.Select(x => x.FirstValue<uint>());
                var existing = Context.Kernel.Feature.CollectionEvents.FirstOrDefault(x => x.Id == id);

                if (rpids.Count() == 0)
                {
                    existing.CollectionReports.Clear();
                }
                else
                {
                    foreach (var rpid in rpids)
                    {
                        var existingReport = Context.Kernel.Feature.CollectionReports.First(x => x.Id == rpid);
                        existing.CollectionReports.Add(existingReport);
                    }
                }
            }

            await Context.ReplyAsync(B((byte)SECS_RESPONSE.LRACK.Ok));
        }
    }
}