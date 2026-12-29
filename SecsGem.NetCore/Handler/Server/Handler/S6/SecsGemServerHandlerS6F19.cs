using SecsGem.NetCore.Feature.Server;
using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Helper;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(6, 19)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    [SecsGemLane(SecsGemLane.Parallel)]
    public class SecsGemServerHandlerS6F19 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var id = Context.Message.SecsItem.ToId();
            var variables = Context.Kernel.Feature.CollectionReports.FirstOrDefault(x => x.Id == id)?.Variables ?? Array.Empty<IVariable>();

            await Context.ReplyAsync(L(await Context.Kernel.Variables.Read(variables)));
        }
    }
}
