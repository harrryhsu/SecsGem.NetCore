using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Client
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
