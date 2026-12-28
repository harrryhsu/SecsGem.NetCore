using System.Net;
using System.Text;

namespace SecsGem.NetCore
{
    public class SecsGemOption
    {
        /// <summary>
        /// SecsGem target network interface
        /// </summary>
        public IPEndPoint Target { get; set; } = new(IPAddress.Any, 5000);

        /// <summary>
        /// Device id, messages with a different device id are rejected with S9F1
        /// </summary>
        public ushort DeviceId { get; set; } = 0;

        /// <summary>
        /// Encoding of text items, use Encoding.Latin1 if the other side shows "Â°C" instead of "°C".
        /// Applies to the whole process, the last created connection wins.
        /// </summary>
        public Encoding TextEncoding { get; set; } = Encoding.UTF8;

        /// <summary>
        /// Socket receive buffer size, does not limit the message size but small values make large messages very slow on Linux
        /// </summary>
        public int TcpBufferSize { get; set; } = 65536;

        /// <summary>
        /// If client should initiate S1F13,
        /// Can also be initialted by calling SecsGemClient.Function.CommunicationEstablish
        /// </summary>
        public bool ActiveConnect { get; set; } = false;

        /// <summary>
        /// Enable debug log through Logger
        /// </summary>
        public bool Debug { get; set; } = false;

        /// <summary>
        /// Debug logger
        /// </summary>
        public Action<string> Logger { get; set; } = Console.WriteLine;

        /// <summary>
        /// Message reply timeout
        /// </summary>
        public int T3 { get; set; } = 1000;

        /// <summary>
        /// Control message (select, link test) reply timeout
        /// </summary>
        public int T6 { get; set; } = 5000;

        /// <summary>
        /// Not selected timeout
        /// </summary>
        public int T7 { get; set; } = 1000;

        /// <summary>
        /// Link Test Interval
        /// </summary>
        public int TLinkTest { get; set; } = 5000;

        internal void DebugLog(string message)
        {
            if (Debug) Logger(message);
        }
    }
}