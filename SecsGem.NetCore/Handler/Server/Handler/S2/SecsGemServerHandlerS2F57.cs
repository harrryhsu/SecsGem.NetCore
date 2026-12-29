using SecsGem.NetCore.Handler;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler
{
    [SecsGemStream(2, 57)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS2F57 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            await Context.ReplyAsync(L(
                Context.Kernel.Feature.CollectionEvents.Where(x => x.Enabled).Select(x => x.Id.ToValue()).ToArray()
            ));
        }
    }
}
