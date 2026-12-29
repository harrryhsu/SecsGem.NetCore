using Microsoft.Data.Sqlite;

namespace SecsGem.NetCore.Storage
{
    /// <summary>
    /// Keeps everything in a SQLite file, so the host does not have to set the equipment up again after a restart. Does nothing once disposed.
    /// </summary>
    public sealed class SqliteStorage : ISecsGemStorage
    {
        private readonly SqliteConnection _connection;

        private bool _disposed;

        /// <param name="path">The file, created if it is not there</param>
        /// <exception cref="SqliteException">The file can not be opened</exception>
        public SqliteStorage(string path)
        {
            _connection = new(new SqliteConnectionStringBuilder { DataSource = path ?? throw new ArgumentNullException(nameof(path)), Pooling = false }.ToString());
            try
            {
                _connection.Open();
                Execute("PRAGMA journal_mode=WAL");
                Execute("CREATE TABLE IF NOT EXISTS setting (key TEXT PRIMARY KEY, value TEXT NOT NULL)");
                Execute("CREATE TABLE IF NOT EXISTS spool (id INTEGER PRIMARY KEY AUTOINCREMENT, time TEXT NOT NULL, stream INTEGER NOT NULL, function INTEGER NOT NULL, reply INTEGER NOT NULL, body BLOB)");
            }
            catch
            {
                _connection.Dispose();
                throw;
            }
        }

        public string GetSetting(string key) => Scalar("SELECT value FROM setting WHERE key = $0", key) as string;

        public void SetSetting(string key, string json) => Execute("INSERT OR REPLACE INTO setting VALUES ($0, $1)", key, json);

        public long CountSpool() => Scalar("SELECT COUNT(*) FROM spool") as long? ?? 0;

        public long GetSpoolBytes() => Scalar("SELECT TOTAL(LENGTH(body)) FROM spool") is double x ? (long)x : 0;

        public string GetSpoolStart() => Scalar("SELECT time FROM spool ORDER BY id LIMIT 1") as string;

        public void AddSpool(string time, byte stream, byte function, bool replyExpected, byte[] body)
        {
            Execute("INSERT INTO spool (time, stream, function, reply, body) VALUES ($0, $1, $2, $3, $4)", time, stream, function, replyExpected, body);
        }

        public SpooledMessage PeekSpool()
        {
            lock (_connection)
            {
                if (_disposed) return null;
                using var command = Create("SELECT id, stream, function, reply, body FROM spool ORDER BY id LIMIT 1");
                using var reader = command.ExecuteReader();
                return reader.Read() ? new(reader.GetInt64(0), reader.GetByte(1), reader.GetByte(2), reader.GetBoolean(3), reader[4] as byte[]) : null;
            }
        }

        public bool RemoveSpool(long id) => Execute("DELETE FROM spool WHERE id = $0", id) > 0;

        public void ClearSpool() => Execute("DELETE FROM spool");

        public void Dispose()
        {
            lock (_connection)
            {
                _disposed = true;
                _connection.Dispose();
            }
        }

        private int Execute(string sql, params object[] args)
        {
            lock (_connection)
            {
                if (_disposed) return 0;
                using var command = Create(sql, args);
                return command.ExecuteNonQuery();
            }
        }

        private object Scalar(string sql, params object[] args)
        {
            lock (_connection)
            {
                if (_disposed) return null;
                using var command = Create(sql, args);
                return command.ExecuteScalar();
            }
        }

        private SqliteCommand Create(string sql, params object[] args)
        {
            var command = _connection.CreateCommand();
            command.CommandText = sql;
            for (var i = 0; i < args.Length; i++) command.Parameters.AddWithValue($"${i}", args[i] ?? DBNull.Value);
            return command;
        }
    }
}
