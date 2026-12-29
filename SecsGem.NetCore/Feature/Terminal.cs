namespace SecsGem.NetCore.Feature
{
    public class Terminal : ITerminal
    {
        public uint Id { get; set; }

        public string Name { get; set; }

        internal Terminal Copy() => (Terminal)MemberwiseClone();
    }
}
