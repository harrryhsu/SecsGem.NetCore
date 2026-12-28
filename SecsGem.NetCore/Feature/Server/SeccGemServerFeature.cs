using SecsGem.NetCore.Enum;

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
        internal Dictionary<string, object> GrantedProcessPrograms { get; } = new();

        public List<Terminal> Terminals { get; } = new();

        public GemServerDevice Device { get; } = new();

        internal byte ProcessState { get; set; }

        internal byte PreviousProcessState { get; set; }

        internal void AddStandard(uint start)
        {
            foreach (var x in System.Enum.GetValues<GemVariable>())
            {
                if (_variables.Values.Any(y => ((Variable)y).Standard == x)) continue;
                SecsId id = start + (uint)x;
                if (x < GemVariable.AlarmId) StatusVariables.Add(new StatusVariable { Id = id, Name = x.ToString(), Unit = "", Standard = x });
                else DataVariables.Add(new DataVariable { Id = id, Description = x.ToString(), Unit = "", Standard = x });
            }

            foreach (var x in System.Enum.GetValues<GemEvent>())
            {
                if (CollectionEvents.All(y => y.Standard != x)) CollectionEvents.Add(new CollectionEvent { Id = start + (uint)x, Name = x.ToString(), Standard = x });
            }
        }

        internal Variable FindVariable(SecsId id) => _variables.TryGetValue(id, out var variable) ? (Variable)variable : null;
    }
}