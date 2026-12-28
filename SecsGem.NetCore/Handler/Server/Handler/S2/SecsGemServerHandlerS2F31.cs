using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 31)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS2F31 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var time = Context.Message.SecsItem.ToText();
            var evt = await Context.Kernel.Emit(new SecsGemSetTimeEvent
            {
                Time = time,
            });
            var res = evt.Success && !evt.Failed ? 0 : 1;

            await Context.ReplyAsync(B((byte)res));
        }
    }
}