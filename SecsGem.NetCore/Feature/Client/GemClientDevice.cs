using Secs4Net;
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
        internal void Set(Item item)
        {
            if (item == null || item.Format != SecsFormat.List || item.Count != 2) return;
            Model = item[0].ToText();
            Revision = item[1].ToText();
        }
    }
}