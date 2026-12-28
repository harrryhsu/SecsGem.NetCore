using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Helper;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(6, 19)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS6F19 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var id = Context.Message.SecsItem.ToId();
            var variables = Context.Kernel.Feature.CollectionReports.FirstOrDefault(x => x.Id == id)?.Variables ?? new();
            await Context.Kernel.RefreshAsync(variables);
            await Context.ReplyAsync(L(variables.Select(x => x.Value.ToItem()).ToArray()));
        }
    }
}
