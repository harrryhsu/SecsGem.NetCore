using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Handler.Common;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(7, 1)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    public class SecsGemServerHandlerS7F1 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var id = Context.Message.SecsItem[0].ToText();
            var pp = Context.Kernel.Feature.ProcessPrograms.FirstOrDefault(x => x.Id == id);
            if (pp == null)
            {
                // Exists once the body arrives with S7F3
                var grant = new object();
                Context.Kernel.Feature.GrantedProcessPrograms[id] = grant;
                _ = ExpectProcessProgram(Context.Kernel, id, grant);
            }

            await Context.ReplyAsync(B((byte)(pp != null ? SECS_RESPONSE.PPGNT.AlreadyHave : SECS_RESPONSE.PPGNT.Ok)));
        }

        /// <summary>
        /// S9F13 if the host does not send the process program
        /// </summary>
        private static async Task ExpectProcessProgram(SecsGemServer kernel, string id, object grant)
        {
            try
            {
                await Task.Delay(kernel._option.ConversationTimeout, kernel.Stopping);
                await kernel.InOrderAsync(async () =>
                {
                    var granted = kernel.Feature.GrantedProcessPrograms;
                    if (!granted.TryGetValue(id, out var current) || current != grant) return;
                    granted.Remove(id);
                    await kernel.SendAsync(new SecsMessage(9, (byte)HsmsErrorCode.ConversationTimeout, false) { SecsItem = L(A("S07F03"), A(id)) });
                });
            }
            catch (Exception ex) when (ex is OperationCanceledException or SecsGemException) { }
        }
    }
}