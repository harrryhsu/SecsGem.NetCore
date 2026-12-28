namespace SecsGem.NetCore.Feature.Server
{
    public class StatusVariable
    {
        public uint Id { get; set; }

        public string Name { get; set; }

        /// <summary>
        /// Sent in the format of its type: string as A, bool as BOOLEAN, int as I4, uint as U4, double as F8, byte[] as B,
        /// object[] as a list and so on, a Secs4Net.Item is sent as it is, null is an empty list
        /// </summary>
        public object Value { get; set; }

        public string Unit { get; set; }
    }
}