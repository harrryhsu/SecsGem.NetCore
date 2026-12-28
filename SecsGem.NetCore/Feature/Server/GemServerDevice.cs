namespace SecsGem.NetCore.Feature.Server
{
    public class GemServerDevice : IGemServerDevice
    {
        public string Model { get; set; }

        public string Revision { get; set; }
    }
}