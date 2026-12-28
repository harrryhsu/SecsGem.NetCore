using Secs4Net;
using SecsGem.NetCore.Event.Client;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(6, 11)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemClientHandlerS6F11 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            var dataId = Context.Message.SecsItem[0].FirstValue<uint>();
            var ceid = Context.Message.SecsItem[1].FirstValue<uint>();

            var ce = new CollectionEvent
            {
                Id = ceid,
                CollectionReports = Context.Message.SecsItem[2]
                    .Items
                    .Select(report => new CollectionReport
                    {
                        Id = report[0].FirstValue<uint>(),
                        DataVariables = report[1]
                            .Items
                            .Select(dv => new DataVariable
                            {
                                Value = dv.GetString(),
                            })
                            .ToList()
                    })
                    .ToList()
            };

            await Context.Kernel.Emit(new SecsGemCollectionEventEvent
            {
                CollectionEvent = ce,
            });

            await Context.ReplyAsync(B(0));
        }
    }
}