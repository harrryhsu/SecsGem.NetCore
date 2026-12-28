using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Event.Client;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(6, 1)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemClientHandlerS6F1 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            var item = Context.Message.SecsItem;
            await Context.Kernel.Emit(new SecsGemTraceDataEvent
            {
                Id = item[0].ToId(),
                Sample = item[1].ToULongs().Single(),
                Time = item[2].ToText(),
                Values = item[3].Items.Select(x => x.ToValue()).ToList(),
            });

            await Context.ReplyAsync(B(0));
        }
    }
}
