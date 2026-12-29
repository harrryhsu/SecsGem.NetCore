using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Helper;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 23)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    public class SecsGemServerHandlerS2F23 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            await Context.ReplyAsync(B((byte)Context.Kernel.Traces.Start(Context.Message.SecsItem)));
        }
    }
}
