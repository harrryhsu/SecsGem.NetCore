namespace SecsGem.NetCore.Storage
{
    /// <summary>
    /// Keeps everything in memory, it is lost when the process stops. The default.
    /// Dispose does nothing, so the same one can be given to the next server in the process.
    /// </summary>
    public sealed class MemoryStorage : ISecsGemStorage
    {
        private readonly object _lock = new();

        private readonly Dictionary<string, string> _settings = new();

        private readonly SortedDictionary<long, (string Time, SpooledMessage Message)> _spool = new();

        private long _nextId = 1;

        public string GetSetting(string key)
        {
            lock (_lock) return _settings.GetValueOrDefault(key);
        }

        public void SetSetting(string key, string json)
        {
            lock (_lock) _settings[key] = json;
        }

        public long CountSpool()
        {
            lock (_lock) return _spool.Count;
        }

        public long GetSpoolBytes()
        {
            lock (_lock) return _spool.Values.Sum(x => (long)(x.Message.Body?.Length ?? 0));
        }

        public string GetSpoolStart()
        {
            lock (_lock) return _spool.Count == 0 ? null : _spool.First().Value.Time;
        }

        public void AddSpool(string time, byte stream, byte function, bool replyExpected, byte[] body)
        {
            lock (_lock)
            {
                var id = _nextId++;
                _spool[id] = (time, new(id, stream, function, replyExpected, body));
            }
        }

        public SpooledMessage PeekSpool()
        {
            lock (_lock) return _spool.Count == 0 ? null : _spool.First().Value.Message;
        }

        public bool RemoveSpool(long id)
        {
            lock (_lock) return _spool.Remove(id);
        }

        public void ClearSpool()
        {
            lock (_lock) _spool.Clear();
        }

        public void Dispose()
        { }
    }
}
