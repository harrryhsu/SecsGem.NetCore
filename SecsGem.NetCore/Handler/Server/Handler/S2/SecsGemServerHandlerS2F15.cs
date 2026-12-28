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
            List<(EquipmentConstant Constant, int Value)> changes = new();
            foreach (var item in Context.Message.SecsItem.Items)
            {
                var id = item[0].ToUInt();
                if (!int.TryParse(item[1].ToText(), out var intVal))
                {
                    await Context.ReplyAsync(B((byte)SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange));
                    return;
                }

                var ec = Context.Kernel.Feature.EquipmentConstants.FirstOrDefault(x => x.Id == id);
                if (ec == null)
                {
                    await Context.ReplyAsync(B((byte)SECS_RESPONSE.EAC.OneOrMoreConstantDoNotExist));
                    return;
                }

                if (intVal > ec.Max || intVal < ec.Min)
                {
                    await Context.ReplyAsync(B((byte)SECS_RESPONSE.EAC.OneOrMoreValueOutOfRange));
                    return;
                }

                changes.Add((ec, intVal));
            }

            // Only applied once every item is valid
            changes.ForEach(x => x.Constant.Value = x.Value);

            await Context.Kernel.Emit(new SecsGemSetEquipmentConstantEvent
            {
                Params = changes.Select(x => x.Constant).ToList()
            });

            await Context.ReplyAsync(B((byte)SECS_RESPONSE.EAC.Ok));
        }
    }
}