using SecsGem.NetCore.Handler;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler
{
    [SecsGemStream(6, 23)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS6F23 : SecsGemServerStreamHandler
    {
        public override SecsValue? Busy => B((byte)SecsAck.RSDA.Busy);

        public override async Task Execute()
        {
            var code = Context.Message.Root.ToULong();
            if (code > 1) throw new ArgumentException($"{code} is not a valid RSDC");
            await Context.ReplyAsync(B(Context.Kernel.Spool.Request(purge: code == 1)));
        }
    }
}
