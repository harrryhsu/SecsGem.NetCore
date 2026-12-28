using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(1, 17)]
    [SecsGemFunctionType(SecsGemFunctionType.Communication)]
    public class SecsGemServerHandlerS1F17 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var state = Context.Kernel.State;
            var changed = await state.HostOnline();
            // Refused if the operator took it offline, 2 is already online
            var res = (byte)(!state.IsOnline ? 1 : changed ? 0 : 2);

            await Context.ReplyAsync(B(res));
        }
    }
}