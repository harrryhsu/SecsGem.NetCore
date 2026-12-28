using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(7, 1)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS7F1 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var id = Context.Message.SecsItem[0].ToText();
            var pp = Context.Kernel.Feature.ProcessPrograms.FirstOrDefault(x => x.Id == id);
            if (pp == null)
            {
                // Exists once the body arrives with S7F3
                var grant = new object();
                Context.Kernel.Feature.GrantedProcessPrograms[id] = grant;
                _ = Context.Kernel.ExpectProcessProgram(id, grant);
            }

            await Context.ReplyAsync(B((byte)(pp != null ? SECS_RESPONSE.PPGNT.AlreadyHave : SECS_RESPONSE.PPGNT.Ok)));
        }
    }
}