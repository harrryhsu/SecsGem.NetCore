using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 21)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS1F21 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            IEnumerable<IDataVariable> items;
            if (Context.Message.Root.Count == 0)
            {
                items = Context.Kernel.Feature.DataVariables;
            }
            else
            {
                items = Context.Message.Root.Items.Select(x =>
                    Context.Kernel.Feature.DataVariables.FirstOrDefault(y => y.Id == x.ToId())
                    ?? new DataVariable { Id = x.ToId() }
                ).ToList();
            }

            await Context.ReplyAsync(L(
                items.Select(x => L(
                    x.Id.ToValue(),
                    A(x.Name),
                    A(x.Unit)
                )).ToArray()
            ));
        }
    }
}