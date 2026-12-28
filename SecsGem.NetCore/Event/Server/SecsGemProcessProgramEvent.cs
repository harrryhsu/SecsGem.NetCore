using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Event.Common;
using SecsGem.NetCore.Feature.Server;

namespace SecsGem.NetCore.Event.Server
{
    public class SecsGemProcessProgramEvent : SecsGemEvent
    {
        public override SecsGemEventType Event => SecsGemEventType.ProcessProgram;

        public ProcessProgram ProcessProgram { get; set; }

        /// <summary>
        /// False if the host sent it
        /// </summary>
        public bool Deleted { get; set; }

        /// <summary>
        /// Anything but Accept refuses the change
        /// </summary>
        public SECS_RESPONSE.ACKC7 Return { get; set; } = SECS_RESPONSE.ACKC7.Accept;
    }
}
