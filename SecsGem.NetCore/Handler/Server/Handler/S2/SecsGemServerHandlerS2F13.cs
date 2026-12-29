using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 13)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS2F13 : SecsGemServerStreamHandler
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
                ).ToList();
            }

            await Context.ReplyAsync(L(
                items.Select(x => x == null ? L() : x.Value.IsEmpty ? A("") : x.Value.Item).ToArray()
            ));
        }
    }
}