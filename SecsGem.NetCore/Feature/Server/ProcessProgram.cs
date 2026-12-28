namespace SecsGem.NetCore.Feature.Server
{
    public class ProcessProgram : IProcessProgram
    {
        public string Id { get; set; }

        public byte[] Body { get; set; } = new byte[0];

        IReadOnlyList<byte> IProcessProgram.Body => Body;

        internal ProcessProgram Copy() => (ProcessProgram)MemberwiseClone();
    }
}
