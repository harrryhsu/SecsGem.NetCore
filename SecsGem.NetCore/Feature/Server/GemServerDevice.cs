namespace SecsGem.NetCore.Feature.Server
{
    public class GemServerDevice : IGemServerDevice
    {
        public string Model { get; set; }

        public string Revision { get; set; }

        /// <summary>
        /// What the equipment is doing, the numbers are up to it. Set with SetProcessState, which tells the host.
        /// </summary>
        public byte ProcessState { get; internal set; }

        public byte PreviousProcessState { get; internal set; }
    }
}