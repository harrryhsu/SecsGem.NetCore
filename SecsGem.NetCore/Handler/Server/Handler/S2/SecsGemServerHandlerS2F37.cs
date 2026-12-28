using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 37)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    public class SecsGemServerHandlerS2F37 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var enabled = Context.Message.SecsItem[0].FirstValue<bool>();
            var ids = Context.Message.SecsItem[1].Items.Select(x => x.ToId()).ToList();
            var valid = Context.Kernel.Feature.Edit(f =>
            {
                // No id means every event
                var events = ids.Count == 0
                    ? f.CollectionEvents.ToList()
                    : ids.Select(x => f.CollectionEvents.FirstOrDefault(y => y.Id == x)).ToList();
                if (events.Contains(null)) return false;

                events.ForEach(x => x.Enabled = enabled);
                return true;
            });

            await Context.ReplyAsync(B((byte)(valid ? 0x0 : 0x1)));
        }
    }
}
