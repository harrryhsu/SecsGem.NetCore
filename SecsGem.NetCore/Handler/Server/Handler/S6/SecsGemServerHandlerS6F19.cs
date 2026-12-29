using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Helper;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(6, 19)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    [SecsGemLane(SecsGemLane.Parallel)]
    public class SecsGemServerHandlerS6F19 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var id = Context.Message.Root.ToId();
            var variables = Context.Kernel.Feature.CollectionReports.FirstOrDefault(x => x.Id == id)?.Variables ?? Array.Empty<IVariable>();

            await Context.ReplyAsync(L(await Context.Kernel.Function.GetReportValues(variables)));
        }
    }
}
