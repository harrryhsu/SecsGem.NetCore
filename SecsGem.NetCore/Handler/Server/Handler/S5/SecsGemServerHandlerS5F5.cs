using SecsGem.NetCore.Handler;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler
{
    [SecsGemStream(5, 5)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS5F5 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var ids = Context.Message.Root.ToIds();
            IEnumerable<IAlarm> items;
            if (ids.Count == 0)
            {
                items = Context.Kernel.Feature.Alarms;
            }
            else
            {
                items = ids.Select(x => Context.Kernel.Feature.Alarms.FirstOrDefault(y => y.Id == x) ?? new Alarm { Id = x }).ToList();
            }

            await Context.ReplyAsync(L(
                items.Select(x => L(
                    B(x.Alcd),
                    x.Id.ToValue(),
                    A(x.Description)
                )).ToArray()
            ));
        }
    }
}
