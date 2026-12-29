using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    /// <summary>
    /// Process program load inquire. Only answers whether the process program already exists, nothing is kept for S7F3:
    /// a host may send S7F3 without asking first, and one that asks and never sends gets no S9F13 conversation timeout.
    /// </summary>
    [SecsGemStream(7, 1)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS7F1 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var id = Context.Message.Root[0].ReadText();
            var exists = Context.Kernel.Feature.ProcessPrograms.Any(x => x.Id == id);
            await Context.ReplyAsync(B((byte)(exists ? SECS_RESPONSE.PPGNT.AlreadyHave : SECS_RESPONSE.PPGNT.Ok)));
        }
    }
}