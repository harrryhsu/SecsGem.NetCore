using SecsGem.NetCore.Feature.Client;
using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Client
{
    [SecsGemStream(6, 11)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemClientHandlerS6F11 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            var ceid = Context.Message.SecsItem[1].ToId();

            var report = new EventReport
            {
                Id = ceid,
                Reports = Context.Message.SecsItem[2]
                    .Items
                    .Select(ToReport)
                    .ToList()
            };

            await Context.Kernel.NotifyAsync(x => x.EventReceived(report));

            await Context.ReplyAsync(B(0));
        }

        private CollectionReport ToReport(Item report)
        {
            var id = report[0].ToId();
            var values = report[1].Items;
            // Someone else may have defined it, or changed it meanwhile
            var known = Context.Kernel.Reports.TryGetValue(id, out var ids) && ids.Length == values.Length;
            return new CollectionReport
            {
                Id = id,
                Variables = values.Select((x, i) => new Variable { Id = known ? ids[i] : default, Value = x.ToSecsValue() }).ToList()
            };
        }
    }
}