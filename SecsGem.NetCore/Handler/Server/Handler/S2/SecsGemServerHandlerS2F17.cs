using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 17)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS2F17 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var now = DateTime.Now.ToSecsTime(Context.Kernel._option.TimeFormat);

            await Context.ReplyAsync(A(now));
        }
    }
}