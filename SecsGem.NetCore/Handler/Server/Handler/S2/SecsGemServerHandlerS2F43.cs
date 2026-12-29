using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Storage;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 43)]
    [SecsGemFunctionType(SecsGemFunctionType.Configuration)]
    public class SecsGemServerHandlerS2F43 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var streams = Context.Message.Root.Items;
            var errors = streams
                .Select(x => (Stream: x[0], Functions: x[1], Code: SpoolQueue.Check(x[0].ToULong(), x[1].Items.Select(y => y.ToULong()))))
                .Where(x => x.Code != 0)
                .Select(x => L(x.Stream, B(x.Code), x.Functions))
                .ToArray();

            // A stream twice is refused as a whole, there is no STRACK for it
            var unique = streams.Select(x => x[0].ToULong()).Distinct().Count() == streams.Count;
            var accepted = errors.Length == 0 && unique && Context.Kernel._option.SpoolMax > 0;
            if (accepted) Context.Kernel.Spool.Select(streams);
            await Context.ReplyAsync(L(B((byte)(accepted ? 0 : 1)), L(errors)));
        }
    }
}
