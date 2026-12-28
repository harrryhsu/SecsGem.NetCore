using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 55)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS2F55 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            List<CollectionEvent> items;
            if (Context.Message.SecsItem.Count == 0)
            {
                items = Context.Kernel.Feature.CollectionEvents;
            }
            else
            {
                items = Context.Message.SecsItem.Items.Select(x =>
                    Context.Kernel.Feature.CollectionEvents.FirstOrDefault(y => y.Id == x.ToUInt())
                    ?? new CollectionEvent { Id = x.ToUInt() }
                ).ToList();
            }

            await Context.ReplyAsync(L(
                items.Select(x => L(
                    U4(x.Id),
                    A(x.Name),
                    L(
                        x.CollectionReports.Select(x => U4(x.Id)).ToArray())
                    )
                ).ToArray()
            ));
        }
    }
}