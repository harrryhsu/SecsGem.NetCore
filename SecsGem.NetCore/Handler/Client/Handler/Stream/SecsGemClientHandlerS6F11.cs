using SecsGem.NetCore.Feature.Client;
using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Client
{
    [SecsGemStream(6, 11)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemClientHandlerS6F11 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            var ceid = Context.Message.Root[1].ToId();

            var report = new EventReport
            {
                Id = ceid,
                Reports = Context.Message.Root[2]
                    .Items
                    .Select(ToReport)
                    .ToList()
            };

            await Context.Kernel.NotifyAsync(x => x.EventReceived(report));

            await Context.ReplyAsync(B(0));
        }

        private CollectionReport ToReport(SecsValue report)
        {
            var id = report[0].ToId();
            var values = report[1].Items;
            // Someone else may have defined it, or changed it meanwhile
            var known = Context.Kernel.Reports.TryGetValue(id, out var ids) && ids.Length == values.Count;
            return new CollectionReport
            {
                Id = id,
                Variables = values.Select((x, i) => new Variable { Id = known ? ids[i] : default, Value = x }).ToList()
            };
        }
    }
}