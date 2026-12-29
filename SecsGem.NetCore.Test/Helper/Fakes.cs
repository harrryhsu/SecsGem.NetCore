using Microsoft.Extensions.Logging;
using Secs4Net;
using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Client;
using SecsGem.NetCore.Feature.Common;
using SecsGem.NetCore.Feature.Server;
using SecsGem.NetCore.State;

namespace SecsGem.NetCore.Test.Helper
{
    /// <summary>
    /// Equipment of which a test only sets what it needs, a throwing one simply throws
    /// </summary>
    /// <summary>
    /// Only what the library does by itself
    /// </summary>
    public sealed class NoEquipment : ISecsGemEquipment
    { }

    public sealed class NoHost : ISecsGemHost
    { }

    public class FakeEquipment : ISecsGemEquipment
    {
        public Func<CommandRequest, CommandResult> OnCommand { get; set; } = _ => SECS_RESPONSE.HCACK.Ok;

        public Action<IReadOnlyList<Variable>> OnRead { get; set; } = _ => { };

        /// <summary>
        /// Set to fill the standard variables like a real equipment would, before OnRead
        /// </summary>
        public SecsGemServer Server { get; set; }

        /// <summary>
        /// ValidateConstants
        /// </summary>
        public Func<IReadOnlyList<EquipmentConstant>, SECS_RESPONSE.EAC> OnConstants { get; set; } = _ => SECS_RESPONSE.EAC.Ok;

        public Action<IReadOnlyList<EquipmentConstant>> OnApply { get; set; } = _ => { };

        public Func<TerminalText, SECS_RESPONSE.ACKC10> OnText { get; set; } = _ => SECS_RESPONSE.ACKC10.Accepted;

        public Func<string, bool> OnTime { get; set; } = _ => true;

        public Func<ProcessProgram, ProcessProgramChange, SECS_RESPONSE.ACKC7> OnProgram { get; set; } = (_, _) => SECS_RESPONSE.ACKC7.Accept;

        public Func<SecsMessage, SecsMessage> OnUnknown { get; set; } = _ => null;

        public Func<GemControlState, GemControlState, Task> OnControl { get; set; } = (_, _) => Task.CompletedTask;

        public Action<GemConnectionState, GemConnectionState> OnConnection { get; set; } = (_, _) => { };

        public Action<SecsGemException> OnError { get; set; } = _ => { };

        // Async on purpose, that is how real ones fail
        public async Task<CommandResult> ExecuteCommand(CommandRequest request) => await Later(() => OnCommand(request));

        public async Task ReadVariables(IReadOnlyList<Variable> variables) => await Later(() =>
        {
            if (Server != null) foreach (var x in variables.Where(x => x.Standard != null)) x.Value = Server.Function.Read(x);
            OnRead(variables);
            return 0;
        });

        public async Task<SECS_RESPONSE.EAC> ValidateConstants(IReadOnlyList<EquipmentConstant> constants) => await Later(() => OnConstants(constants));

        public async Task ApplyConstants(IReadOnlyList<EquipmentConstant> constants) => await Later(() => { OnApply(constants); return 0; });

        public async Task<SECS_RESPONSE.ACKC10> DisplayText(TerminalText text) => await Later(() => OnText(text));

        public async Task<bool> SetTime(string time) => await Later(() => OnTime(time));

        public async Task<SECS_RESPONSE.ACKC7> ChangeProcessProgram(ProcessProgram program, ProcessProgramChange change) => await Later(() => OnProgram(program, change));

        public async Task<SecsMessage> UnknownMessage(SecsMessage message) => await Later(() => OnUnknown(message));

        public Task ControlChanged(GemControlState from, GemControlState to) => OnControl(from, to);

        public async Task ConnectionChanged(GemConnectionState from, GemConnectionState to) => OnConnection(from, to);

        public async Task Error(SecsGemException error) => await Later(() => { OnError(error); return 0; });

        private static async Task<T> Later<T>(Func<T> action)
        {
            await Task.Yield();
            return action();
        }
    }

    /// <summary>
    /// Shows everything in the output of the test, and keeps the errors
    /// </summary>
    public class TestLogger : ILogger
    {
        private readonly string _name;

        public List<string> Errors { get; } = new();

        public TestLogger(string name)
        {
            _name = name;
        }

        public IDisposable BeginScope<TState>(TState state) => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
        {
            var text = formatter(state, exception);
            Console.WriteLine($"{DateTime.Now:ss:fff} {_name} {logLevel} {text} {exception}");
            if (logLevel >= LogLevel.Error) lock (Errors) Errors.Add(text);
        }
    }

    public class TestLogger<T> : TestLogger, ILogger<T>
    {
        public TestLogger() : base(typeof(T).Name)
        { }
    }

    /// <summary>
    /// Host of which a test only sets what it needs
    /// </summary>
    public class FakeHost : ISecsGemHost
    {
        public Action<Alarm> OnAlarm { get; set; } = _ => { };

        public Action<EventReport> OnEvent { get; set; } = _ => { };

        public Action<TraceData> OnTrace { get; set; } = _ => { };

        public Func<TerminalText, SECS_RESPONSE.ACKC10> OnText { get; set; } = _ => SECS_RESPONSE.ACKC10.Accepted;

        public Action<GemConnectionState, GemConnectionState> OnConnection { get; set; } = (_, _) => { };

        public Action<bool> OnOnline { get; set; } = _ => { };

        public Action<SecsGemException> OnError { get; set; } = _ => { };

        public async Task AlarmReceived(Alarm alarm) => OnAlarm(alarm);

        public async Task EventReceived(EventReport report) => OnEvent(report);

        public async Task TraceReceived(TraceData trace) => OnTrace(trace);

        public async Task<SECS_RESPONSE.ACKC10> DisplayText(TerminalText text) => OnText(text);

        public async Task ConnectionChanged(GemConnectionState from, GemConnectionState to) => OnConnection(from, to);

        public async Task EquipmentOnlineChanged(bool online) => OnOnline(online);

        public async Task Error(SecsGemException error) => OnError(error);
    }

    /// <summary>
    /// Storage of which writing the settings fails while Fail is set, like a full disk
    /// </summary>
    public sealed class FailingStorage(Storage.ISecsGemStorage inner) : Storage.ISecsGemStorage
    {
        public bool Fail { get; set; }

        public string GetSetting(string key) => inner.GetSetting(key);

        public void SetSetting(string key, string json)
        {
            if (Fail) throw new IOException("Disk full");
            inner.SetSetting(key, json);
        }

        public long CountSpool() => inner.CountSpool();

        public long GetSpoolBytes() => inner.GetSpoolBytes();

        public string GetSpoolStart() => inner.GetSpoolStart();

        public void AddSpool(string time, byte stream, byte function, bool replyExpected, byte[] body) => inner.AddSpool(time, stream, function, replyExpected, body);

        public Storage.SpooledMessage PeekSpool() => inner.PeekSpool();

        public bool RemoveSpool(long id) => inner.RemoveSpool(id);

        public void ClearSpool() => inner.ClearSpool();

        public void Dispose() => inner.Dispose();
    }
}
