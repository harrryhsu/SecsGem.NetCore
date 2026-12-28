using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Helper;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 49)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS2F49 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var item = Context.Message.SecsItem;
            await Context.ReplyAsync(L(
                B((byte)await SecsGemServerHandlerS2F41.Run(Context.Kernel, item[2].ToText(), item[3], item[1].ToText())),
                L()
            ));
        }
    }
}
