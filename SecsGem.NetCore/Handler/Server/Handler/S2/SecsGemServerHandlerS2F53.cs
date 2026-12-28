using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 53)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS2F53 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            IEnumerable<ICollectionReport> items;
            if (Context.Message.SecsItem.Count == 0)
            {
                items = Context.Kernel.Feature.CollectionReports;
            }
            else
            {
                items = Context.Message.SecsItem.Items.Select(x =>
                    Context.Kernel.Feature.CollectionReports.FirstOrDefault(y => y.Id == x.ToId())
                    ?? new CollectionReport { Id = x.ToId() }
                ).ToList();
            }

            await Context.ReplyAsync(L(
                items.Select(x => L(
                    x.Id.ToItem(),
                    L(
                        x.Variables.Select(x => x.Id.ToItem()).ToArray())
                    )
                ).ToArray()
            ));
        }
    }
}