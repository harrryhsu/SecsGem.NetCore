using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(10, 3)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS10F3 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var id = Context.Message.SecsItem[0].FirstValue<byte>();
            var text = Context.Message.SecsItem[1].ToText();

            var terminal = Context.Kernel.Feature.Terminals.FirstOrDefault(x => x.Id == id);
            if (terminal == null)
            {
                await Context.ReplyAsync(B((byte)SECS_RESPONSE.ACKC10.NotAvailable));
                return;
            }

            var arg = await Context.Kernel.Emit(new SecsGemTerminalDisplayEvent
            {
                Id = id,
                Texts = new List<string> { text }
            });

            await Context.ReplyAsync(B((byte)(arg.Failed ? SECS_RESPONSE.ACKC10.WillNotBeDisplayed : arg.Return)));
        }
    }
}