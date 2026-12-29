using SecsGem.NetCore.Feature.Client;
using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Client
{
    [SecsGemStream(6, 1)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemClientHandlerS6F1 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            var item = Context.Message.SecsItem;
            var trace = new TraceData
            {
                Id = item[0].ToId(),
                Sample = item[1].ToULongs().Single(),
                Time = item[2].ToText(),
                Values = item[3].Items.Select(x => x.ToSecsValue()).ToList(),
            };
            await Context.Kernel.NotifyAsync(x => x.TraceReceived(trace));

            await Context.ReplyAsync(B(0));
        }
    }
}
