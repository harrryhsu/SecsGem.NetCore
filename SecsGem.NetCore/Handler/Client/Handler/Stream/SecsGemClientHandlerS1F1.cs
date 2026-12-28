using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 1)]
    [SecsGemFunctionType(SecsGemFunctionType.Communication)]
    public class SecsGemClientHandlerS1F1 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            // A host has no model and revision
            await Context.ReplyAsync(L());
        }
    }
}
