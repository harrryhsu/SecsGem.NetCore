using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(5, 3)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS5F3 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var enabled = Context.Message.SecsItem[0].FirstValue<byte>() == 128;
            var id = Context.Message.SecsItem[1].ToUInt();
            var alarm = Context.Kernel.Feature.Alarms.FirstOrDefault(x => x.Id == id);

            if (alarm != null)
            {
                alarm.Enabled = enabled;
            }

            await Context.ReplyAsync(B((byte)(alarm != null ? 0x0 : 0x1)));
        }
    }
}