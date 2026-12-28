using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(7, 3)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS7F3 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var id = Context.Message.SecsItem[0].ToText();
            var body = Context.Message.SecsItem[1].ToBytes();
            var pp = Context.Kernel.Feature.ProcessPrograms.FirstOrDefault(x => x.Id == id);

            if (Context.Kernel.Feature.GrantedProcessPrograms.Remove(id) && pp == null)
            {
                pp = new ProcessProgram { Id = id };
                Context.Kernel.Feature.ProcessPrograms.Add(pp);
            }

            if (pp != null)
            {
                pp.Body = body;
            }

            await Context.ReplyAsync(B((byte)(pp != null ? SECS_RESPONSE.ACKC7.Accept : SECS_RESPONSE.ACKC7.PPIDNotFound)));
        }
    }
}