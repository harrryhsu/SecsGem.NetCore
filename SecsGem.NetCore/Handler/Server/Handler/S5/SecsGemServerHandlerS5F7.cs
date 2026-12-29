using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(5, 7)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS5F7 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var alarms = Context.Kernel.Feature.Alarms.Where(x => x.Enabled).ToList();

            await Context.ReplyAsync(L(
                alarms.Select(x => L(
                    B(x.Alcd),
                    x.Id.ToValue(),
                    A(x.Description)
                )).ToArray()
            ));
        }
    }
}