using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Helper;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(6, 23)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS6F23 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var code = Context.Message.SecsItem.ToULongs().Single();
            if (code > 1) throw new ArgumentException($"{code} is not a valid RSDC");
            await Context.ReplyAsync(B(Context.Kernel.Spool.Request(purge: code == 1)));
        }
    }
}
