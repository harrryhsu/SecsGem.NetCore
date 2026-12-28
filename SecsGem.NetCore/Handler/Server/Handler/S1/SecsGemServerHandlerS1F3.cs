using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 3)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS1F3 : SecsGemServerStreamHandler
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

            await Context.Kernel.Emit(new SecsGemGetStatusVariableEvent
            {
                Params = items
            });

            await Context.ReplyAsync(L(
                items.Select(x => x.Value.ToItem()).ToArray()
            ));
        }
    }
}