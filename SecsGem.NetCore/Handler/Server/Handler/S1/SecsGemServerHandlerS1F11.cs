using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 11)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS1F11 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            IEnumerable<StatusVariable> items;
            if (Context.Message.SecsItem.Count == 0)
            {
                items = Context.Kernel.Feature.StatusVariables;
            }
            else
            {
                items = Context.Message.SecsItem.Items.Select(x =>
                    Context.Kernel.Feature.StatusVariables.FirstOrDefault(y => y.Id == x.ToUInt())
                    ?? new StatusVariable { Id = x.ToUInt() }
                ).ToList();
            }

            await Context.ReplyAsync(L(
                items.Select(x => L(
                    U4(x.Id),
                    A(x.Name),
                    A(x.Unit)
                )).ToArray()
            ));
        }
    }
}