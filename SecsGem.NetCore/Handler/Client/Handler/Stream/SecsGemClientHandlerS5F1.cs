using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Event.Client;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(5, 1)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemClientHandlerS5F1 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            var code = Context.Message.SecsItem[0].FirstValue<byte>();
            var id = Context.Message.SecsItem[1].ToUInt();
            var description = Context.Message.SecsItem[2].ToText();

            await Context.Kernel.Emit(new SecsGemAlarmEvent
            {
                Alarm = new Alarm
                {
                    Description = description,
                    Id = id,
                    Enabled = true,
                    Active = code >= 128,
                    Code = (byte)(code & 0x7F)
                }
            });

            await Context.ReplyAsync(B(0));
        }
    }
}