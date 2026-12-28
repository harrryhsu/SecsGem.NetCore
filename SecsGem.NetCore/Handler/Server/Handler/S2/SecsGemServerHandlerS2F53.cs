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
            List<CollectionReport> items;
            if (Context.Message.SecsItem.Count == 0)
            {
                items = Context.Kernel.Feature.CollectionReports;
            }
            else
            {
                items = Context.Message.SecsItem.Items.Select(x =>
                    Context.Kernel.Feature.CollectionReports.FirstOrDefault(y => y.Id == x.ToUInt())
                    ?? new CollectionReport { Id = x.ToUInt() }
                ).ToList();
            }

            await Context.ReplyAsync(L(
                items.Select(x => L(
                    U4(x.Id),
                    L(
                        x.DataVariables.Select(x => x.Id.ToVid()).ToArray())
                    )
                ).ToArray()
            ));
        }
    }
}