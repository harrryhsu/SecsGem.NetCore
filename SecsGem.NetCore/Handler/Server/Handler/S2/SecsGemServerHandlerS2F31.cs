using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 31)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    public class SecsGemServerHandlerS2F31 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var time = Context.Message.SecsItem.ToText();
            Context.ReplyLater(Context.Kernel.ClockTurn, async () =>
            {
                var success = await Context.Kernel.CallAsync(x => x.SetTime(time), false);
                await Context.ReplyAsync(B((byte)(success ? 0 : 1)));
            }, B(1)); // Not done
        }
    }
}
