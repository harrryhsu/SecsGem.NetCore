using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 23)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS1F23 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            IEnumerable<ICollectionEvent> items;
            if (Context.Message.SecsItem.Count == 0)
            {
                items = Context.Kernel.Feature.CollectionEvents;
            }
            else
            {
                items = Context.Message.SecsItem.Items.Select(x =>
                    Context.Kernel.Feature.CollectionEvents.FirstOrDefault(y => y.Id == x.ToId())
                    ?? new CollectionEvent { Id = x.ToId() }
                ).ToList();
            }

            await Context.ReplyAsync(L(
                items.Select(x => L(
                    x.Id.ToItem(),
                    A(x.Name),
                    L(
                        x.CollectionReports
                            .SelectMany(x => x.Variables)
                            .OfType<IDataVariable>()
                            .Select(x => x.Id.ToItem())
                            .ToArray()
                    )
                )).ToArray()
            ));
        }
    }
}