using SecsGem.NetCore.Feature.Common;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.Helper;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Handler.Common;
using static SecsGem.NetCore.SecsValue;

namespace SecsGem.NetCore.Handler.Server
{
    [SecsGemStream(2, 41)]
    [SecsGemFunctionType(SecsGemFunctionType.Operation)]
    [SecsGemLane(SecsGemLane.Parallel)]
    public class SecsGemServerHandlerS2F41 : SecsGemServerStreamHandler
    {
        public override SecsValue? Busy => L(B((byte)SECS_RESPONSE.HCACK.CannotDoNow), L());

        public override async Task Execute()
        {
            var item = Context.Message.Root;
            await Run(Context, item[0].ReadText(), item[1]);
        }

        internal static async Task Run(SecsGemRequestContext<SecsGemServer> context, string name, SecsValue param, string target = null)
        {
            // CPACK of S2F42 is binary, CEPACK of S2F50 is U1
            SecsValue Error(SECS_RESPONSE.CPACK error) => context.Message.F == 49 ? U1((byte)error) : B((byte)error);
            Task Reply(CommandResult result) => context.ReplyAsync(L(
                B((byte)result.Code),
                L(result.Parameters.Select(x => L(A(x.Name), Error(x.Error))).ToArray())
            ));

            var kernel = context.Kernel;
            var pairs = param.Items.Select(x => (Name: x[0].ReadText(), Value: x[1])).ToList();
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
            // What the equipment returns is sent as it is
            await Reply(await kernel.CallAsync(x => x.ExecuteCommand(request), (CommandResult)SECS_RESPONSE.HCACK.CannotDoNow));
        }
    }
}
