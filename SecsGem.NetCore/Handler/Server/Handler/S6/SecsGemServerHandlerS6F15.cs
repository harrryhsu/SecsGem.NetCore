using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(6, 15)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    [SecsGemLane(SecsGemLane.Parallel)]
    public class SecsGemServerHandlerS6F15 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var id = Context.Message.Root.ToId();
            var ce = Context.Kernel.Feature.CollectionEvents.FirstOrDefault(x => x.Id == id) ?? new CollectionEvent { Id = id };

            await Context.ReplyAsync(L(
                U4(0),
                ce.Id.ToValue(),
                await Context.Kernel.Function.GetReports(ce)
            ));
        }
    }
}
