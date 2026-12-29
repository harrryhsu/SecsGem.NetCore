using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 11)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS1F11 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            IEnumerable<IStatusVariable> items;
            if (Context.Message.Root.Count == 0)
            {
                items = Context.Kernel.Feature.StatusVariables;
            }
            else
            {
                items = Context.Message.Root.Items.Select(x =>
                    Context.Kernel.Feature.StatusVariables.FirstOrDefault(y => y.Id == x.ToId())
                    ?? new StatusVariable { Id = x.ToId() }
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