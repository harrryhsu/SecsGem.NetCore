using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(5, 3)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    public class SecsGemServerHandlerS5F3 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var enabled = Context.Message.SecsItem[0].FirstValue<byte>() == 128;
            var id = Context.Message.SecsItem[1].ToId();
            var found = Context.Kernel.Feature.Edit(f =>
            {
                var alarm = f.Alarms.FirstOrDefault(x => x.Id == id);
                if (alarm != null) alarm.Enabled = enabled;
                return alarm != null;
            });

            await Context.ReplyAsync(B((byte)(found ? 0x0 : 0x1)));
        }
    }
}