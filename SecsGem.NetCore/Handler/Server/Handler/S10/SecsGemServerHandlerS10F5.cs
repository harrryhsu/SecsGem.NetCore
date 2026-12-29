using SecsGem.NetCore.Feature.Common;
using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(10, 5)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    [SecsGemLane(SecsGemLane.Terminal)]
    public class SecsGemServerHandlerS10F5 : SecsGemServerStreamHandler
    {
        public override SecsValue? Busy => B((byte)SECS_RESPONSE.ACKC10.WillNotBeDisplayed);

        public override async Task Execute()
        {
            var id = Context.Message.Root[0].ToByte();
            var lines = Context.Message.Root[1].Items.Select(x => x.ReadText()).ToList();

            var terminal = Context.Kernel.Feature.Terminals.FirstOrDefault(x => x.Id == id);
            if (terminal == null)
            {
                await Context.ReplyAsync(B((byte)SECS_RESPONSE.ACKC10.NotAvailable));
                return;
            }

            var display = new TerminalText { Id = id, Lines = lines };
            var result = await Context.Kernel.CallAsync(x => x.DisplayText(display), SECS_RESPONSE.ACKC10.WillNotBeDisplayed);
            await Context.ReplyAsync(B((byte)result));
        }
    }
}