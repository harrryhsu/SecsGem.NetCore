using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 3)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS1F3 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var feature = Context.Kernel.Feature.Current;
            var ids = Context.Message.SecsItem.Items.Select(x => x.ToId()).ToList();
            var variables = ids.Count == 0
                ? feature.StatusVariables.ToList<IVariable>()
                // Unknown ones are sent empty and the equipment is not asked for them
                : ids.Select(x => (IVariable)(feature.FindVariable(x) as StatusVariable ?? new Variable { Id = x })).ToList();

            Context.ReplyLater(async () => await Context.ReplyAsync(L(await Context.Kernel.Variables.Read(variables))));
        }
    }
}
