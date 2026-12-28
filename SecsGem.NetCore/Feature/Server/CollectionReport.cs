namespace SecsGem.NetCore.Feature.Server
{
    public class CollectionReport
    {
        public SecsId Id { get; init; }

        /// <summary>
        /// Status variables, data variables and equipment constants
        /// </summary>
        public List<Variable> Variables { get; set; } = new();
    }
}