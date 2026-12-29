namespace SecsGem.NetCore.Feature.Client
{
    public class ExceptionReport
    {
        public string Timestamp { get; init; }

        public string Id { get; init; }

        public string Type { get; init; }

        public string Message { get; init; }

        public string RecoveryMessage { get; init; }
    }
}
