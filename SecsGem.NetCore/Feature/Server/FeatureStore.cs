using SecsGem.NetCore.Enum;

namespace SecsGem.NetCore.Feature.Server
{
    /// <summary>
    /// What the equipment has. Reading needs no lock and never waits: what you got does not change anymore, read again to see a later edit.
    /// Edit is the only way to change something.
    /// </summary>
    public sealed class FeatureStore
    {
        /// <summary>
        /// Always the last lock to take: nothing in the library waits or locks something else inside of Edit
        /// </summary>
        private readonly object _lock = new();

        private bool _editing;

        private volatile SecsGemServerFeature _current = new();

        /// <summary>
        /// Everything as it was after one edit, the properties below may be from different ones. Only for reading.
        /// </summary>
        internal SecsGemServerFeature Current => _current;

        public IReadOnlyList<IAlarm> Alarms => _current.Alarms;

        public IReadOnlyList<ICollectionEvent> CollectionEvents => _current.CollectionEvents;

        public IReadOnlyList<ICollectionReport> CollectionReports => _current.CollectionReports;

        public IReadOnlyList<ICommand> Commands => _current.Commands;

        public IReadOnlyList<IDataVariable> DataVariables => _current.DataVariables;

        public IReadOnlyList<IEquipmentConstant> EquipmentConstants => _current.EquipmentConstants;

        public IReadOnlyList<IStatusVariable> StatusVariables => _current.StatusVariables;

        public IReadOnlyList<IProcessProgram> ProcessPrograms => _current.ProcessPrograms;

        public IReadOnlyList<ITerminal> Terminals => _current.Terminals;

        public IGemServerDevice Device => _current.Device;

        /// <inheritdoc cref="SecsGemServerFeature.IdOf(GemEvent)"/>
        public SecsId IdOf(GemEvent standard) => _current.IdOf(standard);

        /// <inheritdoc cref="SecsGemServerFeature.IdOf(GemVariable)"/>
        public SecsId IdOf(GemVariable standard) => _current.IdOf(standard);

        /// <inheritdoc cref="SecsGemServerFeature.FindVariable"/>
        public IVariable FindVariable(SecsId id) => _current.FindVariable(id);

        /// <summary>
        /// Change something: Edit(f => f.StatusVariables[0].Value = 25). Works on a copy that replaces the current one when the callback returns,
        /// so everyone sees all of the changes at once, or none if it throws. The copy is of no use after that.
        /// Other edits wait meanwhile, so do nothing slow inside. Replace arrays such as ProcessProgram.Body instead of changing their elements.
        /// </summary>
        /// <exception cref="InvalidOperationException">Called inside of another Edit</exception>
        public void Edit(Action<SecsGemServerFeature> change)
        {
            Edit(f =>
            {
                change(f);
                return true;
            });
        }

        /// <inheritdoc cref="Edit(Action{SecsGemServerFeature})"/>
        /// <returns>What the callback returns</returns>
        public T Edit<T>(Func<SecsGemServerFeature, T> change)
        {
            lock (_lock)
            {
                // The same thread again. Both would replace the current one and one of them would be lost.
                if (_editing) throw new InvalidOperationException("Already inside of Edit, use the parameter of its callback");

                _editing = true;
                try
                {
                    var pending = _current.Copy();
                    var result = change(pending);
                    // Copied again, the callback may have kept or added objects someone else still changes
                    _current = pending.Copy();
                    return result;
                }
                finally
                {
                    _editing = false;
                }
            }
        }

        // Not old, these two only make Edit(async ...) a compile error. It would commit at the first await and lose what comes after it.

        [Obsolete("Edit can not wait for something, do that first and call Edit with the result", true)]
        public void Edit(Func<SecsGemServerFeature, Task> change) => throw new NotSupportedException();

        [Obsolete("Edit can not wait for something, do that first and call Edit with the result", true)]
        public void Edit<T>(Func<SecsGemServerFeature, Task<T>> change) => throw new NotSupportedException();
    }
}
