using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;

namespace SecsGem.NetCore.Test.E2E
{
    /// <summary>
    /// Runs peer.py, a host or equipment made with the independent Python package secsgem.
    /// Needs Python with E2E/requirements.txt installed. The tests are skipped without it, unless
    /// SECSGEM_PYTHON is set to the interpreter to use, then a missing package is a failure (CI).
    /// </summary>
    public sealed class Peer : IDisposable
    {
        private static readonly string Python = Environment.GetEnvironmentVariable("SECSGEM_PYTHON");

        private static readonly Lazy<bool> Available = new(() =>
        {
            try
            {
                using var process = Start("-c", "import secsgem.gem");
                process.WaitForExit();
                return process.ExitCode == 0;
            }
            catch (System.ComponentModel.Win32Exception)
            {
                return false;
            }
        });

        private readonly Process _process;

        private Peer(string role, int port)
        {
            _process = Start(Path.Combine(AppContext.BaseDirectory, "E2E", "peer.py"), role, port.ToString());
            var output = TestContext.Out;
            _process.ErrorDataReceived += (_, e) => { if (e.Data != null) output.WriteLine("peer: " + e.Data); };
            _process.BeginErrorReadLine();
        }

        public static async Task<Peer> Start(string role, int port)
        {
            if (!Available.Value)
            {
                const string message = "Python package secsgem not found, run: pip install -r SecsGem.NetCore.Test/E2E/requirements.txt";
                if (Python != null) Assert.Fail(message);
                Assert.Ignore(message);
            }

            var peer = new Peer(role, port);
            await peer.Read();
            return peer;
        }

        private static Process Start(params string[] args)
        {
            var info = new ProcessStartInfo(Python ?? "python")
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            foreach (var arg in args) info.ArgumentList.Add(arg);
            return Process.Start(info);
        }

        private async Task<string> Read()
        {
            var line = await _process.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(15));
            using var json = JsonDocument.Parse(line ?? throw new IOException("Peer exited"));
            if (json.RootElement.TryGetProperty("error", out var error)) throw new InvalidOperationException(error.GetString());
            return JsonSerializer.Serialize(json.RootElement.GetProperty("ok"), Json);
        }

        private static readonly JsonSerializerOptions Json = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        /// <summary>
        /// Run an operation of peer.py
        /// </summary>
        /// <returns>Result as compact JSON</returns>
        public async Task<string> Call(string op, params object[] args)
        {
            await _process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new { op, args }));
            await _process.StandardInput.FlushAsync();
            return await Read();
        }

        /// <summary>
        /// Send a message, data is JSON in the shape secsgem uses for the message
        /// </summary>
        /// <returns>["S1F2",data]</returns>
        public Task<string> Send(int s, int f, string data = null)
        {
            return Call("send", s, f, data == null ? null : JsonDocument.Parse(data).RootElement);
        }

        /// <summary>
        /// Wait until the peer received something
        /// </summary>
        public async Task<string> Events()
        {
            for (var i = 0; i < 30; i++)
            {
                var events = await Call("events");
                if (events != "[]") return events;
                await Task.Delay(100);
            }
            return "[]";
        }

        /// <summary>
        /// Kills the process, for the other side this is a crash and not a clean disconnect
        /// </summary>
        public void Dispose()
        {
            if (!_process.HasExited) _process.Kill();
            _process.WaitForExit();
            _process.Dispose();
        }

        public static IPEndPoint GetFreeEndPoint()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var endpoint = (IPEndPoint)listener.LocalEndpoint;
            listener.Stop();
            return endpoint;
        }
    }
}
