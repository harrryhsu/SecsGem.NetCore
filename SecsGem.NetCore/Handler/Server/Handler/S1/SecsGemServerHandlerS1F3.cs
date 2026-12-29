using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 3)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    [SecsGemLane(SecsGemLane.Parallel)]
    public class SecsGemServerHandlerS1F3 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var feature = Context.Kernel.Feature;
            var ids = Context.Message.Root.Items.Select(x => x.ToId()).ToList();
            var variables = ids.Count == 0
                ? feature.StatusVariables.ToList<IVariable>()
                // Unknown ones are sent empty and the equipment is not asked for them
                : ids.Select(x => (IVariable)(feature.FindVariable(x) as IStatusVariable) ?? new Variable { Id = x }).ToList();

            await Context.ReplyAsync(L(await Context.Kernel.Function.GetReportValues(variables)));
        }
    }
}
