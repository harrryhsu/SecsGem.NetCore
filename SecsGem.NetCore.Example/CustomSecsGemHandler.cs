using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Common;
using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Example
{
    public class CustomSecsGemHandler : ISecsGemEquipment
    {
        private readonly Equipment _equipment;

        public CustomSecsGemHandler(Equipment equipment)
        {
            _equipment = equipment;
        }

        public async Task<SECS_RESPONSE.HCACK> ExecuteCommand(CommandRequest request)
        {
            switch (request.Command.Name)
            {
                case "START":
                    _equipment.Running = true;
                    return SECS_RESPONSE.HCACK.Ok;

                case "STOP":
                    _equipment.Running = false;
                    return SECS_RESPONSE.HCACK.Ok;

                default:
                    return SECS_RESPONSE.HCACK.InvalidCommand;
            }
        }

        public async Task ReadVariables(IReadOnlyList<Variable> variables)
        {
            foreach (var x in variables)
            {
                if (x.Name == "Test SV 1") x.Value = _equipment.Running;
            }
        }

        public async Task<SECS_RESPONSE.EAC> ApplyConstants(IReadOnlyList<EquipmentConstant> constants)
        {
            foreach (var x in constants)
            {
                if (x.Name == "ARG") _equipment.Arg = (int)x.Value;
            }
            return SECS_RESPONSE.EAC.Ok;
        }

        public async Task<SECS_RESPONSE.ACKC10> DisplayText(TerminalText text)
        {
            _equipment.Display = text.Lines.FirstOrDefault();
            return SECS_RESPONSE.ACKC10.Accepted;
        }

        public async Task Error(SecsGemException error)
        {
            Console.WriteLine($"SecsGem Error: {error}");
        }
    }
}
