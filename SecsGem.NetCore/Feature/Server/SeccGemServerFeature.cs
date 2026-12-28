namespace SecsGem.NetCore.Feature.Server
{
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

        /// <summary>
        /// Granted with S7F1, not sent with S7F3 yet
        /// </summary>
        internal HashSet<string> GrantedProcessPrograms { get; } = new();

        public List<Terminal> Terminals { get; } = new();

        public GemServerDevice Device { get; } = new();

        internal Variable FindVariable(SecsId id) => _variables.TryGetValue(id, out var variable) ? (Variable)variable : null;
    }
}