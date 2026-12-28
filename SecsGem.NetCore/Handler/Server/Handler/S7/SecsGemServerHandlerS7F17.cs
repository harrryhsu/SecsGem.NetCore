using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(7, 17)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS7F17 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var all = Context.Kernel.Feature.ProcessPrograms;
            var remove = Context.Message.SecsItem.Count == 0
                ? all.ToList()
                : Context.Message.SecsItem.Items.Select(x => all.FirstOrDefault(y => y.Id == x.ToText())).ToList();
            var result = remove.Contains(null) ? SECS_RESPONSE.ACKC7.PPIDNotFound : SECS_RESPONSE.ACKC7.Accept;

            foreach (var pp in remove)
            {
                if (result != SECS_RESPONSE.ACKC7.Accept) break;
                var evt = await Context.Kernel.Emit(new SecsGemProcessProgramEvent { ProcessProgram = pp, Deleted = true });
                result = evt.Failed ? SECS_RESPONSE.ACKC7.PermissionNotGranted : evt.Return;
                if (result == SECS_RESPONSE.ACKC7.Accept) all.Remove(pp);
            }

            await Context.ReplyAsync(B((byte)result));
        }
    }
}
