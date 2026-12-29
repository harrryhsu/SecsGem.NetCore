using SecsGem.NetCore.Feature.Common;
using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(10, 5)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    public class SecsGemServerHandlerS10F5 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var id = Context.Message.SecsItem[0].FirstValue<byte>();
            var lines = Context.Message.SecsItem[1].Items.Select(x => x.ToText()).ToList();

            var terminal = Context.Kernel.Feature.Terminals.FirstOrDefault(x => x.Id == id);
            if (terminal == null)
            {
                await Context.ReplyAsync(B((byte)SECS_RESPONSE.ACKC10.NotAvailable));
                return;
            }

            var display = new TerminalText { Id = id, Lines = lines };
            Context.ReplyLater(Context.Kernel.TerminalTurn, async () =>
            {
                var result = await Context.Kernel.CallAsync(x => x.DisplayText(display), SECS_RESPONSE.ACKC10.WillNotBeDisplayed);
                await Context.ReplyAsync(B((byte)result));
            }, B((byte)SECS_RESPONSE.ACKC10.WillNotBeDisplayed));
        }
    }
}