using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 15)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS2F15 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            List<(EquipmentConstant Constant, object Value)> changes = new();
            foreach (var item in Context.Message.SecsItem.Items)
            {
                var id = item[0].ToId();
                var ec = Context.Kernel.Feature.EquipmentConstants.FirstOrDefault(x => x.Id == id);
                if (ec == null)
                {
                    await Context.ReplyAsync(B((byte)SECS_RESPONSE.EAC.OneOrMoreConstantDoNotExist));
                    return;
                }

                if (!ec.TryConvert(item[1].ToValue(), out var value))
                {
                    await Context.ReplyAsync(B((byte)SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange));
                    return;
                }

                changes.Add((ec, value));
            }

            // Only applied once every item is valid
            var before = changes.Select(x => x.Constant.Value).ToList();
            changes.ForEach(x => x.Constant.Value = x.Value);

            var evt = await Context.Kernel.Emit(new SecsGemSetEquipmentConstantEvent
            {
                Params = changes.Select(x => x.Constant).ToList()
            });

            var result = evt.Failed ? SECS_RESPONSE.EAC.Busy : evt.Return;
            if (result != SECS_RESPONSE.EAC.Ok)
            {
                for (var i = 0; i < changes.Count; i++) changes[i].Constant.Value = before[i];
            }

            await Context.ReplyAsync(B((byte)result));
        }
    }
}