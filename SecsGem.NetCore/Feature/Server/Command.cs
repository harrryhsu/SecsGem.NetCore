namespace SecsGem.NetCore.Feature.Server
{
    public class Command : ICommand
    {
        public string Name { get; set; }

        public string Description { get; set; }

        internal Command Copy() => (Command)MemberwiseClone();
    }
}
