using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(7, 17)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS7F17 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            if (Context.Message.SecsItem.Count == 0)
            {
                Context.Kernel.Feature.ProcessPrograms.Clear();
            }
            else
            {
                var pps = Context.Message.SecsItem.Items.Select(x => Context.Kernel.Feature.ProcessPrograms.FirstOrDefault(y => y.Id == x.ToText()));

                if (pps.Any(x => x == null))
                {
                    await Context.ReplyAsync(B((byte)SECS_RESPONSE.ACKC7.PPIDNotFound));
                    return;
                }

                foreach (var pp in pps)
                {
                    Context.Kernel.Feature.ProcessPrograms.Remove(pp);
                }
            }

            await Context.ReplyAsync(B((byte)SECS_RESPONSE.ACKC7.Accept));
        }
    }
}