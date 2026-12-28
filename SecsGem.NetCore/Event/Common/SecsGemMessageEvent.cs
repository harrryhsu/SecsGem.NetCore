using Secs4Net;

namespace SecsGem.NetCore.Event.Common
{
    public class SecsGemMessageEvent : SecsGemEvent
    {
        public override SecsGemEventType Event => SecsGemEventType.Message;

        public SecsMessage Message { get; set; }
    }
}