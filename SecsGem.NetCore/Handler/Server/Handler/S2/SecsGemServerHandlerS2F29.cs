using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 29)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS2F29 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            IEnumerable<IEquipmentConstant> items;
            if (Context.Message.Root.Count == 0)
            {
                items = Context.Kernel.Feature.EquipmentConstants;
            }
            else
            {
                items = Context.Message.Root.Items.Select(x =>
                    Context.Kernel.Feature.EquipmentConstants.FirstOrDefault(y => y.Id == x.ToId())
                    ?? new EquipmentConstant { Id = x.ToId() }
                ).ToList();
            }

            await Context.ReplyAsync(L(
                items.Select(x => L(
                    x.Id.ToValue(),
                    A(x.Name),
                    OrEmptyText(x.Min),
                    OrEmptyText(x.Max),
                    OrEmptyText(x.Default),
                    A(x.Unit)
                )).ToArray()
            ));
        }

        // No limit or no default is sent as empty text
        private static SecsValue OrEmptyText(SecsValue x) => x.IsEmpty ? A("") : x;
    }
}