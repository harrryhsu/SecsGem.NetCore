using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Event.Server;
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

            var evt = await Context.Kernel.Emit(new SecsGemProcessProgramEvent { ProcessProgram = new ProcessProgram { Id = id, Body = body } });
            var result = evt.Failed ? SECS_RESPONSE.ACKC7.PermissionNotGranted : evt.Return;
            if (result == SECS_RESPONSE.ACKC7.Accept)
            {
                if (pp == null) Context.Kernel.Feature.ProcessPrograms.Add(evt.ProcessProgram);
                else pp.Body = body;
            }

            await Context.ReplyAsync(B((byte)result));
        }
    }
}
