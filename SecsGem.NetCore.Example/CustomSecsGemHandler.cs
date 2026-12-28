using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Event.Server;

namespace SecsGem.NetCore.Example
{
    public class CustomSecsGemHandler : ISecsGemServerEventHandler
    {
        private readonly Equipment _equipment;

        public CustomSecsGemHandler(Equipment equipment)
        {
            _equipment = equipment;
        }

        public async Task CommandExecute(SecsGemCommandExecuteEvent evt)
        {
            switch (evt.Cmd.Name)
            {
                case "START":
                    _equipment.Running = true;
                    break;

                case "STOP":
                    _equipment.Running = false;
                    break;

                default:
                    break;
            }
        }

        public async Task Error(SecsGemErrorEvent evt)
        {
            Console.WriteLine($"SecsGem Error: {evt.Message} {evt.Exception}");
        }

        public async Task GetStatusVariable(SecsGemGetStatusVariableEvent evt)
        {
            foreach (var sv in evt.Params)
            {
                switch (sv.Name)
                {
                    case "Test SV 1":
                        sv.Value = _equipment.Running;
                        break;

                    default:
                        break;
                }
            }
        }

        public async Task SetEquipmentConstant(SecsGemSetEquipmentConstantEvent evt)
        {
            foreach (var ec in evt.Params)
            {
                switch (ec.Name)
                {
                    case "ARG":
                        _equipment.Arg = (int)ec.Value;
                        break;

                    default:
                        break;
                }
            }
        }

        public async Task TerminalDisplay(SecsGemTerminalDisplayEvent evt)
        {
            _equipment.Display = evt.Texts.FirstOrDefault();
            evt.Return = SECS_RESPONSE.ACKC10.Accepted;
        }
    }
}