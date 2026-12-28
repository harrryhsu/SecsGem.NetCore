using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Helper;
using Secs4Net;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Handler.Common;
using SecsGem.NetCore.State.Server;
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
            await Run(Context, item[0].ToText(), item[1]);
        }

        internal static async Task Run(SecsGemRequestContext<SecsGemServer> context, string name, Item param, string target = null)
        {
            Task Reply(SECS_RESPONSE.HCACK result) => context.ReplyAsync(L(B((byte)result), L()));

            var kernel = context.Kernel;
            var values = param.Items.ToDictionary(x => x[0].ToText(), x => x[1].ToValue());
            var command = kernel.Feature.Commands.FirstOrDefault(x => x.Name == name);
            if (command == null)
            {
                await Reply(SECS_RESPONSE.HCACK.InvalidCommand);
                return;
            }

            var request = new CommandRequest { Command = command, Params = values, Target = target };
            context.ReplyLater(async () =>
            {
                if (!kernel.Commands.Wait(0))
                {
                    await Reply(SECS_RESPONSE.HCACK.CannotDoNow);
                    return;
                }

                // On another thread, the equipment may block instead of await
                var running = Task.Run(async () =>
                {
                    try
                    {
                        // Last check before something moves, it may have waited for the thread
                        if (!kernel.State.IsExact(GemServerStateModel.ControlOnlineRemote)) return SECS_RESPONSE.HCACK.CannotDoNow;
                        return await kernel.CallAsync(x => x.ExecuteCommand(request), SECS_RESPONSE.HCACK.CannotDoNow);
                    }
                    finally
                    {
                        kernel.Commands.Release();
                    }
                });
                using var answered = new CancellationTokenSource();
                if (await Task.WhenAny(running, Task.Delay(kernel._option.CommandReplyTimeout, answered.Token)) == running)
                {
                    answered.Cancel();
                    await Reply(await running);
                    return;
                }

                _ = ReportRefusal(kernel, name, running);
                await Reply(SECS_RESPONSE.HCACK.AsyncCompletion);
            });
        }

        /// <summary>
        /// The host was already told that the command finishes later
        /// </summary>
        private static async Task ReportRefusal(SecsGemServer kernel, string name, Task<SECS_RESPONSE.HCACK> running)
        {
            var result = await running;
            if (result is SECS_RESPONSE.HCACK.Ok or SECS_RESPONSE.HCACK.AsyncCompletion) return;
            await kernel.ReportAsync(new SecsGemException($"Command {name} ended with {result} after the host was told that it finishes later"));
        }
    }
}
