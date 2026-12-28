using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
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
            var item = Context.Message.SecsItem;
            await Context.ReplyAsync(L(
                B((byte)await Run(Context.Kernel, item[0].ToText(), item[1])),
                L()
            ));
        }

        internal static async Task<SECS_RESPONSE.HCACK> Run(SecsGemServer kernel, string name, Item param, string target = null)
        {
            var values = param.Items.ToDictionary(x => x[0].ToText(), x => x[1].ToValue());
            var command = kernel.Feature.Commands.FirstOrDefault(x => x.Name == name);
            if (command == null) return SECS_RESPONSE.HCACK.InvalidCommand;

            var request = new CommandRequest { Command = command, Params = values, Target = target };
            return await kernel.CallAsync(x => x.ExecuteCommand(request), SECS_RESPONSE.HCACK.CannotDoNow);
        }
    }
}
