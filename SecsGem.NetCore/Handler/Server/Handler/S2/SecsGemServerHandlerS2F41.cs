using SecsGem.NetCore.Error;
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
            await Run(Context, item[0].ToText(), item[1]);
        }

        internal static async Task Run(SecsGemRequestContext<SecsGemServer> context, string name, Item param, string target = null)
        {
            // CPACK of S2F42 is binary, CEPACK of S2F50 is U1
            Item Error(SECS_RESPONSE.CPACK error) => context.Message.F == 49 ? U1((byte)error) : B((byte)error);
            Task Reply(CommandResult result) => context.ReplyAsync(L(
                B((byte)result.Code),
                L(result.Parameters.Select(x => L(A(x.Name), Error(x.Error))).ToArray())
            ));

            var kernel = context.Kernel;
            var pairs = param.Items.Select(x => (Name: x[0].ToText(), Value: x[1].ToSecsValue())).ToList();
            var command = kernel.Feature.Commands.FirstOrDefault(x => x.Name == name);
            if (command == null)
            {
                await Reply(SECS_RESPONSE.HCACK.InvalidCommand);
                return;
            }

            // A name the dictionary can not hold, the host gets to know which one
            var invalid = pairs.Where((x, i) => x.Name == null || pairs.FindIndex(y => y.Name == x.Name) != i).Select(x => (x.Name ?? "", SECS_RESPONSE.CPACK.InvalidFormat)).ToArray();
            if (invalid.Length > 0)
            {
                await Reply(new CommandResult(SECS_RESPONSE.HCACK.ParameterError, invalid));
                return;
            }
            var values = pairs.ToDictionary(x => x.Name, x => x.Value);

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
                        if (!kernel.State.CanOperate) return SECS_RESPONSE.HCACK.CannotDoNow;
                        return await kernel.CallAsync(x => x.ExecuteCommand(request), (CommandResult)SECS_RESPONSE.HCACK.CannotDoNow);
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
        private static async Task ReportRefusal(SecsGemServer kernel, string name, Task<CommandResult> running)
        {
            var result = (await running).Code;
            if (result is SECS_RESPONSE.HCACK.Ok or SECS_RESPONSE.HCACK.AsyncCompletion) return;
            await kernel.ReportAsync(new SecsGemException($"Command {name} ended with {result} after the host was told that it finishes later"));
        }
    }
}
