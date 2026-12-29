using SecsGem.NetCore.Helper;

namespace SecsGem.NetCore.Feature.Client
{
    public class GemClientDevice
    {
        public string Model { get; set; }

        public string Revision { get; set; }

        /// <summary>
        /// From S1F13 or S1F14, some equipment leaves it out
        /// </summary>
        internal void Set(SecsValue? body)
        {
            if (body is not { Format: SecsFormat.List, Count: 2 } item) return;
            Model = item[0].ReadText();
            Revision = item[1].ReadText();
        }
    }
}