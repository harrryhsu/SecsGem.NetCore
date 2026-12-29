using Microsoft.Extensions.Hosting;
using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Feature.Common;
using SecsGem.NetCore.Feature.Server;
using System.Threading.Channels;

namespace SecsGem.NetCore.Example
{
    /// <summary>
    /// Ids of the tool, the host knows them from the GEM manual of the equipment
    /// </summary>
    public static class Ids
    {
        // Variables and constants share one id space
        public const uint Temperature = 1;
        public const uint Pressure = 2;
        // Standard ones the host uses, the tool picks their ids like any other
        public const uint ControlState = 10;
        public const uint Clock = 11;
        public const uint MaxTemperature = 100;
        public const uint LotId = 200;
        public const uint RecipeName = 201;
        public const uint WaferNumber = 202;
        public const uint WaferTemperature = 203;

        public const uint LotStarted = 1;
        public const uint WaferDone = 2;
        public const uint LotCompleted = 3;
        public const uint LotAborted = 4;
        public const uint ControlLocal = 5;
        public const uint ControlRemote = 6;

        public const uint Overheat = 1;
    }

    /// <summary>
    /// Connects the machine to the library: what the host wants goes to the machine, what the machine does is reported to the host.
    /// A hosted service, so it listens to the machine from the start and not only once the host asks for something.
    /// </summary>
    public class EtchToolGem : BackgroundService, ISecsGemEquipment
    {
        private readonly EtchTool _tool;

        private readonly SecsGemServer _gem;

        /// <summary>
        /// Sent one after the other, so the host gets them in order and the machine never waits for the host
        /// </summary>
        private readonly Channel<Func<Task>> _reports = Channel.CreateUnbounded<Func<Task>>();

        public EtchToolGem(EtchTool tool, SecsGemServer gem)
        {
            _tool = tool;
            _gem = gem;

            tool.StateChanged += x => _gem.Function.SetProcessState((byte)x);
            tool.LotStarted += (lot, recipe) => Report(Ids.LotStarted, (Ids.LotId, lot), (Ids.RecipeName, recipe));
            // With its temperature: a status variable is read when the event is sent, the chamber may be cold again by then
            tool.WaferDone += (lot, wafer, temperature) => Report(Ids.WaferDone, (Ids.LotId, lot), (Ids.WaferNumber, wafer), (Ids.WaferTemperature, temperature));
            tool.LotFinished += (lot, completed) => Report(completed ? Ids.LotCompleted : Ids.LotAborted, (Ids.LotId, lot));
            tool.OverheatChanged += x => _reports.Writer.TryWrite(() => _gem.Function.S5F1AlarmReportSend(Ids.Overheat, x));
        }

        /// <summary>
        /// What the host can see and use
        /// </summary>
        public static void Setup(SecsGemServerFeature feature)
        {
            feature.Device.Model = "ETCH-1";
            feature.Device.Revision = "1.0";
            // Measured when the host asks, see ReadVariables
            feature.StatusVariables.Add(new StatusVariable { Id = Ids.Temperature, Name = "Temperature", Unit = "C" });
            feature.StatusVariables.Add(new StatusVariable { Id = Ids.Pressure, Name = "Pressure", Unit = "mTorr" });
            // Only have a value with their event, see Report
            feature.DataVariables.Add(new DataVariable { Id = Ids.LotId, Name = "LotId" });
            feature.DataVariables.Add(new DataVariable { Id = Ids.RecipeName, Name = "RecipeName" });
            feature.DataVariables.Add(new DataVariable { Id = Ids.WaferNumber, Name = "WaferNumber" });
            feature.DataVariables.Add(new DataVariable { Id = Ids.WaferTemperature, Name = "WaferTemperature", Unit = "C" });
            // The library checks the limits, the host can not set anything else
            feature.EquipmentConstants.Add(new EquipmentConstant { Id = Ids.MaxTemperature, Name = "MaxTemperature", Unit = "C", Min = 50.0, Max = 120.0, Default = 90.0 });
            // The host enables what it is interested in
            feature.CollectionEvents.Add(new CollectionEvent { Id = Ids.LotStarted, Name = "LotStarted", DataVariables = { Ids.LotId, Ids.RecipeName } });
            feature.CollectionEvents.Add(new CollectionEvent { Id = Ids.WaferDone, Name = "WaferDone", DataVariables = { Ids.LotId, Ids.WaferNumber, Ids.WaferTemperature } });
            feature.CollectionEvents.Add(new CollectionEvent { Id = Ids.LotCompleted, Name = "LotCompleted", DataVariables = { Ids.LotId } });
            feature.CollectionEvents.Add(new CollectionEvent { Id = Ids.LotAborted, Name = "LotAborted", DataVariables = { Ids.LotId } });
            feature.Alarms.Add(new Alarm { Id = Ids.Overheat, Description = "Chamber too hot" });
            feature.Commands.Add(new Command { Name = "START", Description = "Process a lot, LOT and RECIPE" });
            feature.Commands.Add(new Command { Name = "STOP", Description = "Abort the running lot" });
            feature.Terminals.Add(new Terminal { Id = 1, Name = "Operator screen" });
            // What GEM requires: the ones above with their own ids, the rest from 900001. The library sends the standard events, ReadVariables fills the values.
            feature.StatusVariables.Add(GemStandards.StatusVariable(GemVariable.ControlState, Ids.ControlState));
            feature.StatusVariables.Add(GemStandards.StatusVariable(GemVariable.Clock, Ids.Clock));
            feature.CollectionEvents.Add(GemStandards.Event(GemEvent.ControlLocal, Ids.ControlLocal));
            feature.CollectionEvents.Add(GemStandards.Event(GemEvent.ControlRemote, Ids.ControlRemote));
            GemStandards.AddAll(feature, 900000);
        }

        #region Host to machine

        public async Task<CommandResult> ExecuteCommand(CommandRequest request)
        {
            switch (request.Command.Name)
            {
                case "START":
                    // Everything from the host has to be checked, and it helps to tell what is wrong
                    if (request.Params.GetValueOrDefault("LOT").ToText() is not { Length: > 0 } lot) return Wrong("LOT");
                    var name = request.Params.GetValueOrDefault("RECIPE").ToText();
                    var program = _gem.Feature.ProcessPrograms.FirstOrDefault(x => x.Id == name);
                    if (program == null) return Wrong("RECIPE");

                    // It only starts here, the events tell the host how it goes on
                    return _tool.Start(lot, name, Recipe.Parse(program.Body.ToArray())) ? SECS_RESPONSE.HCACK.AsyncCompletion : SECS_RESPONSE.HCACK.CannotDoNow;

                case "STOP":
                    return _tool.Stop() ? SECS_RESPONSE.HCACK.AsyncCompletion : SECS_RESPONSE.HCACK.CannotDoNow;

                default:
                    return SECS_RESPONSE.HCACK.InvalidCommand;
            }
        }

        private static CommandResult Wrong(string parameter) => new(SECS_RESPONSE.HCACK.ParameterError, (parameter, SECS_RESPONSE.CPACK.InvalidValue));

        public async Task ReadVariables(IReadOnlyList<Variable> variables)
        {
            foreach (var x in variables)
            {
                // What the library knows, a tool could also use its own value here
                if (x.Standard != null) x.Value = _gem.Function.Read(x);
                else if (x.Id == Ids.Temperature) x.Value = _tool.Temperature;
                else if (x.Id == Ids.Pressure) x.Value = _tool.Pressure;
            }
        }

        // Also called on start with what the host set the last time. Min and Max are checked already, this tool has no other rule.
        public async Task<SECS_RESPONSE.EAC> ValidateConstants(IReadOnlyList<EquipmentConstant> constants) => SECS_RESPONSE.EAC.Ok;

        public async Task ApplyConstants(IReadOnlyList<EquipmentConstant> constants)
        {
            foreach (var x in constants)
            {
                if (x.Id == Ids.MaxTemperature) _tool.MaxTemperature = x.Value.ToDouble();
            }
        }

        // The library keeps accepted ones until the process stops, a real tool would also save them to disk here
        // and add them to ProcessPrograms in Setup
        public async Task<SECS_RESPONSE.ACKC7> ChangeProcessProgram(ProcessProgram program, ProcessProgramChange change)
        {
            if (change == ProcessProgramChange.Deleted) return SECS_RESPONSE.ACKC7.Accept;
            // Better refused now than in the middle of a lot
            return Recipe.Parse(program.Body) == null ? SECS_RESPONSE.ACKC7.UnSupportedMode : SECS_RESPONSE.ACKC7.Accept;
        }

        public async Task<SECS_RESPONSE.ACKC10> DisplayText(TerminalText text)
        {
            Console.WriteLine($"  [tool] Operator screen: {string.Join(" / ", text.Lines)}");
            return SECS_RESPONSE.ACKC10.Accepted;
        }

        #endregion

        #region Machine to host

        /// <summary>
        /// Send an event with the values that belong to it
        /// </summary>
        private void Report(uint eventId, params (uint Id, SecsValue Value)[] values)
        {
            _reports.Writer.TryWrite(async () =>
            {
                // No need to care about the connection: the library sends it, keeps it for later, or drops it if nobody wants it
                await _gem.Function.S6F11EventReportSend(eventId, values.ToDictionary(x => (SecsId)x.Id, x => x.Value));
            });
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (var send in _reports.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await send();
                }
                catch (SecsGemException ex)
                {
                    // The host refused it or did not answer. It is only thrown, Error is not called for it.
                    Console.WriteLine($"  [tool] Event not sent: {ex.Code} {ex.Message}");
                }
            }
        }

        #endregion
    }
}
