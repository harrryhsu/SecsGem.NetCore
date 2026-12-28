using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Event.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 41)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS2F41 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var cmd = Context.Message.SecsItem[0].ToText();
            var param = Context.Message.SecsItem[1].Items.ToDictionary(x => x[0].ToText(), x => x[1].ToValue());
            var existing = Context.Kernel.Feature.Commands.FirstOrDefault(x => x.Name == cmd);
            SECS_RESPONSE.HCACK ret;

            if (existing == null)
            {
                ret = SECS_RESPONSE.HCACK.InvalidCommand;
            }
            else
            {
                var evt = await Context.Kernel.Emit(new SecsGemCommandExecuteEvent
                {
                    Cmd = existing,
                    Params = param,
                });
                ret = evt.Return;
            }

            await Context.ReplyAsync(L(
                B((byte)ret),
                L()
            ));
        }
    }
}