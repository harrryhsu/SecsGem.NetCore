using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 55)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS2F55 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            IEnumerable<ICollectionEvent> items;
            if (Context.Message.Root.Count == 0)
            {
                items = Context.Kernel.Feature.CollectionEvents;
            }
            else
            {
                items = Context.Message.Root.Items.Select(x =>
                    Context.Kernel.Feature.CollectionEvents.FirstOrDefault(y => y.Id == x.ToId())
                    ?? new CollectionEvent { Id = x.ToId() }
                ).ToList();
            }

            await Context.ReplyAsync(L(
                items.Select(x => L(
                    x.Id.ToValue(),
                    A(x.Name),
                    L(
                        x.CollectionReports.Select(x => x.ToValue()).ToArray())
                    )
                ).ToArray()
            ));
        }
    }
}