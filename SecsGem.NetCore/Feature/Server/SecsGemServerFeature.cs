using SecsGem.NetCore.Standard;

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

        /// <summary>
        /// Shares nothing with this one except the values themselves
        /// </summary>
        internal SecsGemServerFeature Copy()
        {
            var copy = new SecsGemServerFeature();
            copy.Device.Model = Device.Model;
            copy.Device.Revision = Device.Revision;
            copy.Device.ProcessState = Device.ProcessState;
            copy.Device.PreviousProcessState = Device.PreviousProcessState;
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
            copy.CollectionEvents.AddRange(CollectionEvents.Select(x => x.Copy()));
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

        /// <summary>
        /// Id of the event that stands for this one of GEM, empty if there is none
        /// </summary>
        public SecsId IdOf(GemEvent standard) => CollectionEvents.FirstOrDefault(x => x.Standard == standard)?.Id ?? default;

        /// <summary>
        /// Id of the variable that stands for this one of GEM, empty if there is none
        /// </summary>
        public SecsId IdOf(GemVariable standard) => _variables.Values.Cast<Variable>().FirstOrDefault(x => x.Standard == standard)?.Id ?? default;

        /// <summary>
        /// The status variable, data variable or constant with this id, they share one id space
        /// </summary>
        public Variable FindVariable(SecsId id) => _variables.TryGetValue(id, out var variable) ? (Variable)variable : null;
    }
}