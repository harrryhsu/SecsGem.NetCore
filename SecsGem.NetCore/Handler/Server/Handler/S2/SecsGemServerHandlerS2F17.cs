using Secs4Net;
using SecsGem.NetCore.Handler.Common;
using System.Globalization;
using static Secs4Net.Item;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 17)]
    [SecsGemFunctionType(SecsGemFunctionType.ReadOnly)]
    public class SecsGemServerHandlerS2F17 : SecsGemServerStreamHandler
    {
        public override async Task Execute()
        {
            var now = DateTime.Now.ToString("o", CultureInfo.InvariantCulture);

            await Context.ReplyAsync(A(now));
        }
    }
}