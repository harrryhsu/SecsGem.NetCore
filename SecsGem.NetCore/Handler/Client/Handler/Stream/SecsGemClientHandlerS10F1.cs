using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(10, 1)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemClientHandlerS10F1 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            var id = Context.Message.SecsItem[0].FirstValue<byte>();
            var text = Context.Message.SecsItem[1].ToText();

            var evt = await Context.Kernel.Emit(new SecsGemTerminalDisplayEvent
            {
                Id = id,
                Texts = new string[] { text },
            });

            await Context.ReplyAsync(B((byte)evt.Return));
        }
    }
}