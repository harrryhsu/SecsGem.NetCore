namespace SecsGem.NetCore.Feature.Server
{
    public class CollectionReport : ICollectionReport
    {
        public SecsId Id { get; init; }

        /// <summary>
        /// Status variables, data variables and equipment constants
        /// </summary>
        public List<Variable> Variables { get; set; } = new();

        IReadOnlyList<IVariable> ICollectionReport.Variables => Variables;

        internal CollectionReport Copy(Func<Variable, Variable> getVariable)
        {
            var copy = (CollectionReport)MemberwiseClone();
            copy.Variables = Variables.Select(getVariable).ToList();
            return copy;
        }
    }
}
