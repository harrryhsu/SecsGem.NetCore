using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(5, 5)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS5F5 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var ids = SecsId.FromMany(Context.Message.SecsItem);
            IEnumerable<Alarm> items;
            if (ids.Count == 0)
            {
                items = Context.Kernel.Feature.Current.Alarms;
            }
            else
            {
                items = ids.Select(x => Context.Kernel.Feature.Current.Alarms.FirstOrDefault(y => y.Id == x) ?? new Alarm { Id = x }).ToList();
            }

            await Context.ReplyAsync(L(
                items.Select(x => L(
                    B(x.Alcd),
                    x.Id.ToItem(),
                    A(x.Description)
                )).ToArray()
            ));
        }
    }
}