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
            IEnumerable<EquipmentConstant> items;
            if (Context.Message.SecsItem.Count == 0)
            {
                items = Context.Kernel.Feature.EquipmentConstants;
            }
            else
            {
                items = Context.Message.SecsItem.Items.Select(x =>
                    Context.Kernel.Feature.EquipmentConstants.FirstOrDefault(y => y.Id == x.ToUInt())
                    ?? new EquipmentConstant { Id = x.ToUInt() }
                ).ToList();
            }

            await Context.ReplyAsync(L(
                items.Select(x => L(
                    U4(x.Id),
                    A(x.Name),
                    A(x.Min.ToString()),
                    A(x.Max.ToString()),
                    A(x.Default.ToString()),
                    A(x.Unit)
                )).ToArray()
            ));
        }
    }
}