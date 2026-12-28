using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(6, 15)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS6F15 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var id = Context.Message.SecsItem.ToUInt();
            var ce = Context.Kernel.Feature.CollectionEvents.FirstOrDefault(x => x.Id == id) ?? new CollectionEvent { Id = id };

            await Context.Kernel.Emit(new SecsGemGetDataVariableEvent
            {
                Params = ce.CollectionReports.SelectMany(x => x.DataVariables)
            });

            await Context.ReplyAsync(L(
                U4(0),
                U4(id),
                L(
                    ce.CollectionReports
                        .Select(x => L(
                            U4(x.Id),
                            L(
                                x.DataVariables
                                .Select(x => x.Value.ToItem())
                                .ToArray()
                        )
                    )).ToArray()
                )
            ));
        }
    }
}