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
            var item = Context.Message.SecsItem[1];
            // A zero-length ALID is every alarm
            var all = item.Count == 0;
            var id = all ? default : item.ToId();
            var found = Context.Kernel.Feature.Edit(f =>
            {
                var alarms = f.Alarms.Where(x => all || x.Id == id).ToList();
                foreach (var alarm in alarms) alarm.Enabled = enabled;
                return all || alarms.Count > 0;
            });

            await Context.ReplyAsync(B((byte)(found ? 0x0 : 0x1)));
        }
    }
}