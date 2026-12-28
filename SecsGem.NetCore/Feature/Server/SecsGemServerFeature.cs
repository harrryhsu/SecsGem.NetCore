using SecsGem.NetCore.Enum;

namespace SecsGem.NetCore.Feature.Server
{
    /// <summary>
    /// What the equipment has, to be changed. Belongs to one Edit of SecsGemServer.Feature.
    /// </summary>
    public class SecsGemServerFeature
    {
        private readonly Dictionary<SecsId, object> _variables = new();

        public SecsGemServerFeature()
        {
            DataVariables = new(x => x.Id, _variables);
            EquipmentConstants = new(x => x.Id, _variables);
            StatusVariables = new(x => x.Id, _variables);
        }

        public UniqueList<Alarm> Alarms { get; } = new(x => x.Id);

        public UniqueList<CollectionEvent> CollectionEvents { get; } = new(x => x.Id);

        public UniqueList<CollectionReport> CollectionReports { get; } = new(x => x.Id);

        public List<Command> Commands { get; } = new();

        public UniqueList<DataVariable> DataVariables { get; }

        public UniqueList<EquipmentConstant> EquipmentConstants { get; }

        public UniqueList<StatusVariable> StatusVariables { get; }

        public List<ProcessProgram> ProcessPrograms { get; } = new();

        public List<Terminal> Terminals { get; } = new();

        public GemServerDevice Device { get; } = new();

        internal byte ProcessState { get; set; }

        internal byte PreviousProcessState { get; set; }

        /// <summary>
        /// Shares nothing with this one except the values themselves
        /// </summary>
        internal SecsGemServerFeature Copy()
        {
            var copy = new SecsGemServerFeature { ProcessState = ProcessState, PreviousProcessState = PreviousProcessState };
            copy.Device.Model = Device.Model;
            copy.Device.Revision = Device.Revision;
            copy.Alarms.AddRange(Alarms.Select(x => x.Copy()));
            copy.Commands.AddRange(Commands.Select(x => x.Copy()));
            copy.ProcessPrograms.AddRange(ProcessPrograms.Select(x => x.Copy()));
            copy.Terminals.AddRange(Terminals.Select(x => x.Copy()));
            copy.StatusVariables.AddRange(StatusVariables.Select(x => (StatusVariable)x.Copy()));
            copy.DataVariables.AddRange(DataVariables.Select(x => (DataVariable)x.Copy()));
            copy.EquipmentConstants.AddRange(EquipmentConstants.Select(x => (EquipmentConstant)x.Copy()));

            // Links go to the copies, or to a copy of their own if the item is not in the lists
            Variable GetVariable(Variable x) => copy.FindVariable(x.Id) ?? x.Copy();
            copy.CollectionReports.AddRange(CollectionReports.Select(x => x.Copy(GetVariable)));
            var reports = copy.CollectionReports.ToDictionary(x => x.Id);
            copy.CollectionEvents.AddRange(CollectionEvents.Select(x => x.Copy(y => reports.GetValueOrDefault(y.Id) ?? y.Copy(GetVariable))));
            return copy;
        }

        /// <summary>
        /// Take over the values the equipment accepted
        /// </summary>
        internal void SetConstants(IEnumerable<EquipmentConstant> constants)
        {
            foreach (var x in constants)
            {
                // Null if it was removed meanwhile
                var ec = EquipmentConstants.FirstOrDefault(y => y.Id == x.Id);
                if (ec != null) ec.Value = x.Value;
            }
        }

        internal void AddStandard(uint start)
        {
            foreach (var x in System.Enum.GetValues<GemVariable>())
            {
                if (_variables.Values.Any(y => ((Variable)y).Standard == x)) continue;
                SecsId id = start + (uint)x;
                if (x < GemVariable.AlarmId) StatusVariables.Add(new StatusVariable { Id = id, Name = x.ToString(), Unit = "", Standard = x });
                else DataVariables.Add(new DataVariable { Id = id, Name = x.ToString(), Unit = "", Standard = x });
            }

            foreach (var x in System.Enum.GetValues<GemEvent>())
            {
                if (CollectionEvents.All(y => y.Standard != x)) CollectionEvents.Add(new CollectionEvent { Id = start + (uint)x, Name = x.ToString(), Standard = x });
            }
        }

        internal Variable FindVariable(SecsId id) => _variables.TryGetValue(id, out var variable) ? (Variable)variable : null;
    }
}