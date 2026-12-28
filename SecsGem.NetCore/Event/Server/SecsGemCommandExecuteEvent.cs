using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Event.Server
{
    public class SecsGemCommandExecuteEvent : SecsGemEvent
    {
        public override SecsGemEventType Event => SecsGemEventType.CommandExecute;

        public Command Cmd;

        public Dictionary<string, object> Params = new();

        /// <summary>
        /// Part of the equipment the command is for (OBJSPEC of S2F49), null for S2F41
        /// </summary>
        public string Target { get; set; }

        public SECS_RESPONSE.HCACK Return { get; set; } = SECS_RESPONSE.HCACK.Ok;
    }
}