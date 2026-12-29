using SecsGem.NetCore.Feature.Client;
using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Handler.Common;

namespace SecsGem.NetCore.Handler.Client
{
    [SecsGemStream(5, 9)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemClientHandlerS5F9 : SecsGemClientStreamHandler
    {
        public override async Task Execute()
        {
            var exception = new ExceptionReport
            {
                Timestamp = Context.Message.Root[0].ReadText(),
                Id = Context.Message.Root[1].ReadText(),
                Type = Context.Message.Root[2].ReadText(),
                Message = Context.Message.Root[3].ReadText(),
                RecoveryMessage = string.Join("", Context.Message.Root[4].Items.Select(x => x.ReadText())),
            };
            await Context.Kernel.NotifyAsync(x => x.ExceptionReceived(exception));

            await Context.ReplyAsync();
        }
    }
}