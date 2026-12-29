using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.Helper;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 49)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    [SecsGemLane(SecsGemLane.Parallel)]
    public class SecsGemServerHandlerS2F49 : SecsGemServerStreamHandler
    {
        public override SecsValue? Busy => L(B((byte)SECS_RESPONSE.HCACK.CannotDoNow), L());

        public override async Task Execute()
        {
            var item = Context.Message.Root;
            await SecsGemServerHandlerS2F41.Run(Context, item[2].ReadText(), item[3], item[1].ReadText());
        }
    }
}
