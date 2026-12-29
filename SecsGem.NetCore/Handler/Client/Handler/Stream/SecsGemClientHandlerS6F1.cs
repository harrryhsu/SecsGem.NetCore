using SecsGem.NetCore.Feature.Client;
using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Client
{
    [SecsGemStream(6, 1)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemClientHandlerS6F1 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            var item = Context.Message.Root;
            var trace = new TraceData
            {
                Id = item[0].ToId(),
                Sample = item[1].ToULong(),
                Time = item[2].ReadText(),
                Values = item[3].Items.Select(x => x).ToList(),
            };
            await Context.Kernel.NotifyAsync(x => x.TraceReceived(trace));

            await Context.ReplyAsync(B(0));
        }
    }
}
