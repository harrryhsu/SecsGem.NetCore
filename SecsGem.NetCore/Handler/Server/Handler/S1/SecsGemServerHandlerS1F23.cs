using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 23)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS1F23 : SecsGemServerStreamHandler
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
                    // What the equipment says it provides, not what the host linked
                    L(x.DataVariables.Select(x => x.ToValue()).ToArray())
                )).ToArray()
            ));
        }
    }
}