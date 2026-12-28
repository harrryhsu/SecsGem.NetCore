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

            if (!Context.Kernel.Feature.GrantedProcessPrograms.Remove(id) && pp == null)
            {
                await Context.ReplyAsync(B((byte)SECS_RESPONSE.ACKC7.PPIDNotFound));
                return;
            }

            var program = new ProcessProgram { Id = id, Body = body };
            var change = pp == null ? ProcessProgramChange.Created : ProcessProgramChange.Edited;
            var result = await Context.Kernel.CallAsync(x => x.ChangeProcessProgram(program, change), SECS_RESPONSE.ACKC7.PermissionNotGranted);
            if (result == SECS_RESPONSE.ACKC7.Accept)
            {
                if (pp == null) Context.Kernel.Feature.ProcessPrograms.Add(program);
                else pp.Body = body;
            }

            await Context.ReplyAsync(B((byte)result));
        }
    }
}
