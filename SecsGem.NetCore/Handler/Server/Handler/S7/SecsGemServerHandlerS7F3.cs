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
    [SecsGemLane(SecsGemLane.ProcessPrograms)]
    public class SecsGemServerHandlerS7F3 : SecsGemServerStreamHandler
    {
        public override Item Busy => B((byte)SECS_RESPONSE.ACKC7.PermissionNotGranted);

        public override async Task Execute()
        {
            var kernel = Context.Kernel;
            var id = Context.Message.SecsItem[0].ToText();
            var body = Context.Message.SecsItem[1].ToBytes();
            bool Exists() => kernel.Feature.ProcessPrograms.Any(x => x.Id == id);

            // S7F1 is optional, not every host sends it. In line, where S7F1 keeps them.
            await kernel.InOrderAsync(async () => kernel.ExpectedProcessPrograms.Remove(id));

            var program = new ProcessProgram { Id = id, Body = body };
            var change = Exists() ? ProcessProgramChange.Edited : ProcessProgramChange.Created;
            var result = await kernel.CallAsync(x => x.ChangeProcessProgram(program, change), SECS_RESPONSE.ACKC7.PermissionNotGranted);
            if (result == SECS_RESPONSE.ACKC7.Accept)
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
