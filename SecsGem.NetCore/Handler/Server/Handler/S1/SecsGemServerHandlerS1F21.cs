using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 21)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS1F21 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            IEnumerable<DataVariable> items;
            if (Context.Message.SecsItem.Count == 0)
            {
                items = Context.Kernel.Feature.DataVariables;
            }
            else
            {
                items = Context.Message.SecsItem.Items.Select(x =>
                    Context.Kernel.Feature.DataVariables.FirstOrDefault(y => y.Id == x.ToText())
                    ?? new DataVariable { Id = x.ToText() }
                ).ToList();
            }

            await Context.ReplyAsync(L(
                items.Select(x => L(
                    x.Id.ToVid(),
                    A(x.Description),
                    A(x.Unit)
                )).ToArray()
            ));
        }
    }
}