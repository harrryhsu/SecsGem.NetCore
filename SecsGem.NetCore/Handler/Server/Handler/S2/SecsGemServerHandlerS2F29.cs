using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 29)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS2F29 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            IEnumerable<IEquipmentConstant> items;
            if (Context.Message.SecsItem.Count == 0)
            {
                items = Context.Kernel.Feature.EquipmentConstants;
            }
            else
            {
                items = Context.Message.SecsItem.Items.Select(x =>
                    Context.Kernel.Feature.EquipmentConstants.FirstOrDefault(y => y.Id == x.ToId())
                    ?? new EquipmentConstant { Id = x.ToId() }
                ).ToList();
            }

            await Context.ReplyAsync(L(
                items.Select(x => L(
                    x.Id.ToItem(),
                    A(x.Name),
                    OrEmptyText(x.Min),
                    OrEmptyText(x.Max),
                    OrEmptyText(x.Default),
                    A(x.Unit)
                )).ToArray()
            ));
        }

        // No limit or no default is sent as empty text
        private static Item OrEmptyText(SecsValue x) => x.IsEmpty ? A("") : x.Item;
    }
}