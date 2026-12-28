using Microsoft.Extensions.Logging;
using Secs4Net;
using SecsGem.NetCore.Connection;
using SecsGem.NetCore.Error;
using SecsGem.NetCore.Mutex;

namespace SecsGem.NetCore
{
    /// <summary>
    /// What the server and the client have in common: the connection, the order of the messages, and every call into the code of the user
    /// </summary>
    public abstract class SecsGemPeer<THandler> : IAsyncDisposable where THandler : class, ISecsGemHandler
    {
        /// <summary>
        /// Every received message before it is handled, for logging. Do not block and do not keep the message.
        /// </summary>
        public event Action<SecsMessage> MessageReceived;

        internal readonly SecsGemOption _option;

        /// <summary>
        /// Messages and connection changes are handled one at a time in the order they happened
        /// </summary>
        private readonly AsyncExecutionLock _lock = new();

        private THandler _handler;

        private protected HsmsLink _link;

        private protected THandler UserHandler
        {
            get => _handler;
            set => _handler = value ?? throw new ArgumentNullException(nameof(value));
        }

        /// <summary>
        /// Provides the handler of a single call instead of UserHandler, a service with its own scope
        /// </summary>
        internal Func<Func<THandler, Task>, Task> HandlerScope { get; set; }

        internal SecsGemPeer(SecsGemOption option, THandler handler)
        {
            if (option.Target == null) throw new ArgumentException("Target");

            _option = option;
            _handler = handler;
        }

        #region Connection

        private protected HsmsLink Open(bool active)
        {
            var link = new HsmsLink(_option, active, OnLinkState, OnMessage, ReportAsync);
            _link = link;
            link.Start();
            return link;
        }

        internal async Task Disconnect()
        {
            if (_link != null) await _link.DisposeAsync();
        }

        private void OnLinkState(HsmsLink link, HsmsLinkState state)
        {
            _ = InOrderAsync(async () =>
            {
                try
                {
                    await HandleLinkState(link, state);
                }
                catch (Exception ex)
                {
                    await ReportAsync(new SecsGemException("Error during connection handling", ex));
                }
            });
        }

        private Task OnMessage(HsmsLink link, PrimaryMessageWrapper message)
        {
            return InOrderAsync(async () =>
            {
                try
                {
                    MessageReceived?.Invoke(message.PrimaryMessage);
                }
                catch (Exception ex)
                {
                    await ReportAsync(new SecsGemException("Error in MessageReceived", ex));
                }

                try
                {
                    await HandleMessage(link, message);
                }
                catch (Exception ex)
                {
                    await ReportAsync(new SecsGemException("Error during request handling", ex));
                }
            });
        }

        private protected abstract Task HandleLinkState(HsmsLink link, HsmsLinkState state);

        private protected abstract Task HandleMessage(HsmsLink link, PrimaryMessageWrapper message);

        internal virtual async Task<SecsMessage> SendAsync(SecsMessage message, CancellationToken ct = default)
        {
            var link = _link;
            if (link == null)
            {
                var error = new SecsGemConnectionException("Not connected") { Code = "not_connected" };
                await ReportAsync(error);
                throw error;
            }

            return await link.SendAsync(message, ct);
        }

        internal Task<SecsMessage> SendAsync(byte s, byte f, Item item = null, CancellationToken ct = default)
        {
            return SendAsync(new SecsMessage(s, f) { SecsItem = item }, ct);
        }

        #endregion

        /// <summary>
        /// Run between two messages
        /// </summary>
        internal Task InOrderAsync(Func<Task> action) => _lock.ExecuteAsync(action);

        /// <summary>
        /// Run in the background once the message being handled is answered
        /// </summary>
        internal void AfterMessage(Func<Task> action)
        {
            // One after another in the order asked, the host follows the state from the order of the events
            lock (_afterLock)
            {
                _after = _after.ContinueWith(async _ =>
                {
                    try
                    {
                        await InOrderAsync(() => Task.CompletedTask);
                        await action();
                    }
                    catch (Exception ex)
                    {
                        await ReportAsync(new SecsGemException("Error in the background", ex));
                    }
                }, TaskScheduler.Default).Unwrap();
            }
        }

        private readonly object _afterLock = new();

        private Task _after = Task.CompletedTask;

        #region Handler

        /// <summary>
        /// Call the code of the user, throws what it throws
        /// </summary>
        private protected async Task<T> CallAsync<T>(Func<THandler, Task<T>> call)
        {
            T result = default;
            async Task Run(THandler x) => result = await call(x);
            await (HandlerScope == null ? Run(UserHandler) : HandlerScope(Run));
            return result;
        }

        /// <summary>
        /// Call the code of the user, a failure is reported and answered with the fallback
        /// </summary>
        internal async Task<T> CallAsync<T>(Func<THandler, Task<T>> call, T fallback)
        {
            try
            {
                return await CallAsync(call);
            }
            catch (Exception ex)
            {
                await ReportAsync(new SecsGemException($"{typeof(THandler).Name} failed", ex));
                return fallback;
            }
        }

        /// <returns>False if it failed, that is already reported</returns>
        internal Task<bool> NotifyAsync(Func<THandler, Task> call)
        {
            return CallAsync(async x =>
            {
                await call(x);
                return true;
            }, false);
        }

        /// <summary>
        /// Tell the user about a failure, never throws
        /// </summary>
        internal async Task ReportAsync(SecsGemException error)
        {
            try
            {
                _option.Log(LogLevel.Error, error.Message, error);
                await CallAsync(async x =>
                {
                    await x.Error(error);
                    return true;
                });
            }
            catch (Exception ex)
            {
                try
                {
                    _option.Log(LogLevel.Error, $"{typeof(THandler).Name}.Error failed", ex);
                }
                catch { } // The logger itself is broken
            }
        }

        #endregion

        public virtual async ValueTask DisposeAsync()
        {
            await Disconnect();
        }
    }
}
