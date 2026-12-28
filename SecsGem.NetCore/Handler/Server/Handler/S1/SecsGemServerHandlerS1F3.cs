using SecsGem.NetCore.Helper;
using Secs4Net;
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
            IEnumerable<Variable> items;
            if (Context.Message.SecsItem.Count == 0)
            {
                items = Context.Kernel.Feature.StatusVariables.ToList();
            }
            else
            {
                items = Context.Message.SecsItem.Items.Select(x =>
                    (Variable)Context.Kernel.Feature.StatusVariables.FirstOrDefault(y => y.Id == x.ToId())
                    // Unknown, sent empty and the equipment is not asked for it
                    ?? new Variable { Id = x.ToId() }
                ).ToList();
            }

            await Context.ReplyAsync(L(await Context.Kernel.Variables.Read(items)));
        }
    }
}