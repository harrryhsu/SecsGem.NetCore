using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(7, 17)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    [SecsGemLane(SecsGemLane.ProcessPrograms)]
    public class SecsGemServerHandlerS7F17 : SecsGemServerStreamHandler
    {
        public override SecsValue? Busy => B((byte)SECS_RESPONSE.ACKC7.PermissionNotGranted);

        public override async Task Execute()
        {
            var ids = Context.Message.Root.Items.Select(x => x.ReadText()).ToList();
            await Context.ReplyAsync(B((byte)await Delete(ids)));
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
