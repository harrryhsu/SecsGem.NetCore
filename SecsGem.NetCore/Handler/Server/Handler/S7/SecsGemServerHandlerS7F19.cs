using SecsGem.NetCore.Handler;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler
{
    [SecsGemStream(7, 19)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS7F19 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            await Context.ReplyAsync(L(
                Context.Kernel.Feature.ProcessPrograms.Select(x => A(x.Id)).ToArray()
            ));
        }
    }
}
