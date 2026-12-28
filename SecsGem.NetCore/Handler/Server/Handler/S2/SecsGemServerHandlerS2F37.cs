using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 37)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS2F37 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var enabled = Context.Message.SecsItem[0].FirstValue<bool>();
            var ids = Context.Message.SecsItem[1].Items;

            // No id means every event
            var events = ids.Length == 0
                ? Context.Kernel.Feature.CollectionEvents.ToList()
                : ids.Select(x => Context.Kernel.Feature.CollectionEvents.FirstOrDefault(y => y.Id == x.ToId())).ToList();

            var valid = !events.Any(x => x == null);
            if (valid)
            {
                events.ForEach(x => x.Enabled = enabled);
            }

            await Context.ReplyAsync(B((byte)(valid ? 0x0 : 0x1)));
        }
    }
}