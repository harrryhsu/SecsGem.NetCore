using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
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
            var ids = Context.Message.SecsItem.Items.Select(x => x.ToText()).ToList();
            Context.ReplyLater(Context.Kernel.ProcessProgramsTurn, async () => await Context.ReplyAsync(B((byte)await Delete(ids))), B((byte)SECS_RESPONSE.ACKC7.PermissionNotGranted));
        }

        private async Task<SECS_RESPONSE.ACKC7> Delete(List<string> ids)
        {
            var feature = Context.Kernel.Feature;
            var all = feature.Current.ProcessPrograms;
            // No id means all of them
            var remove = ids.Count == 0 ? all : ids.Distinct().Select(x => all.FirstOrDefault(y => y.Id == x)).ToList();
            if (remove.Contains(null)) return SECS_RESPONSE.ACKC7.PPIDNotFound;

            foreach (var x in remove)
            {
                var program = x.Copy();
                var result = await Context.Kernel.CallAsync(y => y.ChangeProcessProgram(program, ProcessProgramChange.Deleted), SECS_RESPONSE.ACKC7.PermissionNotGranted);
                if (result != SECS_RESPONSE.ACKC7.Accept) return result;
                feature.Edit(f => f.ProcessPrograms.RemoveAll(y => y.Id == x.Id));
            }
            return SECS_RESPONSE.ACKC7.Accept;
        }
    }
}
