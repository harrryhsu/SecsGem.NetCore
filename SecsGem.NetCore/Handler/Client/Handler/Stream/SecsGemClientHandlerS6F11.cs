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

            var ce = new CollectionEvent
            {
                Id = ceid,
                CollectionReports = Context.Message.SecsItem[2]
                    .Items
                    .Select(report => new CollectionReport
                    {
                        Id = report[0].ToId(),
                        Variables = report[1]
                            .Items
                            .Select(dv => new Variable
                            {
                                Value = dv.ToValue(),
                            })
                            .ToList()
                    })
                    .ToList()
            };

            await Context.Kernel.NotifyAsync(x => x.EventReceived(ce));

            await Context.ReplyAsync(B(0));
        }
    }
}