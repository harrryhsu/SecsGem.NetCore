using SecsGem.NetCore.Handler;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler
{
    [SecsGemStream(7, 3)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    [SecsGemLane(SecsGemLane.ProcessPrograms)]
    public class SecsGemServerHandlerS7F3 : SecsGemServerStreamHandler
    {
        internal const int MaxPrograms = 1000;

        internal const long MaxTotalBytes = 64 * 1024 * 1024;

        public override SecsValue? Busy => B((byte)SecsAck.ACKC7.PermissionNotGranted);

        public override async Task Execute()
        {
            var kernel = Context.Kernel;
            var id = Context.Message.Root[0].ReadRequiredText();
            var body = Context.Message.Root[1].ToBytes();

            var programs = kernel.Feature.ProcessPrograms;
            var current = programs.FirstOrDefault(x => x.Id == id);
            var totalBytes = programs.Sum(x => (long)(x.Body?.Count ?? 0)) - (current?.Body?.Count ?? 0) + body.Length;
            if ((current == null && programs.Count >= MaxPrograms) || totalBytes > MaxTotalBytes)
            {
                await Context.ReplyAsync(B((byte)SecsAck.ACKC7.StorageLimitError));
                return;
            }

            var program = new ProcessProgram { Id = id, Body = body };
            var change = current != null ? ProcessProgramChange.Edited : ProcessProgramChange.Created;
            var result = await kernel.CallAsync(x => x.ChangeProcessProgram(program, change), SecsAck.ACKC7.PermissionNotGranted);
            if (result == SecsAck.ACKC7.Accept)
            {
                kernel.Feature.Edit(f =>
                {
                    // The operator may have added or removed it meanwhile
                    var existing = f.ProcessPrograms.FirstOrDefault(x => x.Id == id);
                    if (existing != null) existing.Body = body;
                    else f.ProcessPrograms.Add(new ProcessProgram { Id = id, Body = body });
                });
            }

            await Context.ReplyAsync(B((byte)result));
        }
    }
}
