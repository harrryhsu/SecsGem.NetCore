using Microsoft.Extensions.Logging;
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
        /// Device id, messages with a different device id are rejected with S9F1 (except function 1, which secs4net does not check)
        /// </summary>
        public ushort DeviceId { get; set; } = 0;

        /// <summary>
        /// Encoding of text items, use Encoding.Latin1 if the other side shows "Â°C" instead of "°C".
        /// Applies to the whole process, the last created connection wins.
        /// </summary>
        public Encoding TextEncoding { get; set; } = Encoding.UTF8;

        /// <summary>
        /// Format of the times that are sent, older hosts may only know Long (16 characters) or Short (12 characters)
        /// </summary>
        public SecsTimeFormat TimeFormat { get; set; } = SecsTimeFormat.Extended;

        /// <summary>
        /// Socket receive buffer size, does not limit the message size but small values make large messages very slow on Linux
        /// </summary>
        public int TcpBufferSize { get; set; } = 65536;

        /// <summary>
        /// Errors, and every message at the Debug level. AddSecsGem uses the one of the host.
        /// Without one, warnings and errors go to Console.Error, set NullLogger.Instance to turn that off.
        /// </summary>
        public ILogger Logger { get; set; }

        /// <summary>
        /// Message reply timeout, 45 seconds in the standard
        /// </summary>
        public int T3 { get; set; } = 45000;

        /// <summary>
        /// Control message (select, link test) reply timeout
        /// </summary>
        public int T6 { get; set; } = 5000;

        /// <summary>
        /// Not selected timeout, 10 seconds in the standard
        /// </summary>
        public int T7 { get; set; } = 10000;

        /// <summary>
        /// Link Test Interval
        /// </summary>
        public int TLinkTest { get; set; } = 5000;

        /// <summary>
        /// Handlers of messages running or waiting for their lane at once. Past it the other side gets the busy reply right away,
        /// so it can not pile up work. What a closed connection left running still counts.
        /// </summary>
        public int MaxRunningHandlers { get; set; } = 64;

        /// <summary>
        /// Server only, where the equipment keeps what the host configured (reports, enabled events and alarms, constants, spooling)
        /// and the spooled messages. GEM requires to keep them, so use a SqliteStorage or your own in production.
        /// Null for a MemoryStorage, lost when the process stops. One per server, disposed when the server stops.
        /// </summary>
        public ISecsGemStorage Storage { get; set; }

        /// <summary>
        /// Server only, control state after the start: EquipmentOffline, HostOffline to wait for the host, OnlineLocal or OnlineRemote
        /// to go online once the host is there. A lost connection does not go back to it.
        /// </summary>
        public GemControlState InitialControlState { get; set; } = GemControlState.HostOffline;

        /// <summary>
        /// Server only, messages kept while the host is away if it asked for spooling, 0 to not support it
        /// </summary>
        public int SpoolMax { get; set; } = 10000;

        /// <summary>
        /// Server only, size of the messages kept while the host is away, the first limit that is reached counts
        /// </summary>
        public long SpoolMaxBytes { get; set; } = 100 * 1024 * 1024;

        /// <summary>
        /// Server only, drop the oldest messages instead of the new one once SpoolMax or SpoolMaxBytes is reached
        /// </summary>
        public bool SpoolOverwrite { get; set; } = false;

        /// <summary>
        /// Server only, maximum number of reports the host can define with S2F33
        /// </summary>
        public int MaxReports { get; set; } = 1000;

        /// <summary>
        /// Server only, maximum number of variables in a single report defined with S2F33
        /// </summary>
        public int MaxVariablesPerReport { get; set; } = 1000;

        /// <summary>
        /// Server only, maximum number of process programs accepted with S7F3
        /// </summary>
        public int MaxProcessPrograms { get; set; } = 1000;

        /// <summary>
        /// Server only, maximum total size in bytes of all process programs accepted with S7F3
        /// </summary>
        public long MaxProcessProgramBytes { get; set; } = 64 * 1024 * 1024;

        /// <summary>
        /// Server only, maximum number of active traces started with S2F23
        /// </summary>
        public int MaxTraces { get; set; } = 100;

        /// <summary>
        /// Server only, maximum number of values in a single S6F1 trace message
        /// </summary>
        public int MaxTraceValuesPerMessage { get; set; } = 100_000;

        /// <summary>
        /// Server only, maximum bytes of samples waiting for their trace group to complete across all traces
        /// </summary>
        public long MaxTraceBufferedBytes { get; set; } = 64 * 1024 * 1024;

        internal bool LogsMessages => Logger?.IsEnabled(LogLevel.Debug) == true;

        internal void Log(LogLevel level, string message, Exception ex = null)
        {
            if (Logger != null) Logger.Log(level, ex, "{Message}", message);
            else if (level >= LogLevel.Warning) Console.Error.WriteLine($"SecsGem {level}: {message}{(ex == null ? "" : Environment.NewLine + ex)}");
        }
    }
}
