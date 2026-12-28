using Secs4Net;
using SecsGem.NetCore.Connection;
using SecsGem.NetCore.Enum;
using SecsGem.NetCore.Mutex;

namespace SecsGem.NetCore.Handler.Common
{
    public abstract class SecsGemStreamHandler<TKernel>
    {
        public SecsGemRequestContext<TKernel> Context { get; set; }

        public abstract Task Execute();
    }

    public class SecsGemRequestContext<TKernel>
    {
        private readonly HsmsLink _link;

        private readonly PrimaryMessageWrapper _primary;

        public TKernel Kernel { get; }

        public SecsMessage Message => _primary.PrimaryMessage;

        public bool HasReplied { get; private set; }

        /// <summary>
        /// Saves what the message changed, the other side relies on it once it has the reply
        /// </summary>
        internal Action BeforeReply { get; set; }

        internal bool IsClosed => _link.IsClosed;

        internal CancellationToken Closed => _link.Closed;

        internal Func<Task> Later { get; private set; }

        /// <summary>
        /// Lock for Later, null if it can run at any time
        /// </summary>
        internal AsyncExecutionLock Turn { get; private set; }

        internal SecsGemRequestContext(TKernel kernel, HsmsLink link, PrimaryMessageWrapper primary)
        {
            Kernel = kernel;
            _link = link;
            _primary = primary;
        }

        /// <summary>
        /// For everything slow: the action runs once Execute returned and has to reply, other messages are handled meanwhile
        /// </summary>
        public void ReplyLater(Func<Task> action) => ReplyLater(null, action);

        /// <param name="turn">Actions with the same one run one after the other in the order of the messages</param>
        internal void ReplyLater(AsyncExecutionLock turn, Func<Task> action)
        {
            ArgumentNullException.ThrowIfNull(action);
            if (HasReplied || Later != null) throw new InvalidOperationException($"Replied has already been set: {Message}");
            Turn = turn;
            Later = action;
        }

        /// <summary>
        /// Reply with the next function of the same stream
        /// </summary>
        public Task ReplyAsync(Item item = null)
        {
            return ReplyAsync(new SecsMessage(Message.S, (byte)(Message.F + 1), false) { SecsItem = item });
        }

        /// <summary>
        /// Reply with SxF0
        /// </summary>
        public Task AbortAsync()
        {
            return ReplyAsync(new SecsMessage(Message.S, 0, false));
        }

        internal async Task ReplyAsync(SecsMessage reply)
        {
            if (HasReplied) throw new InvalidOperationException($"Replied has already been set: {Message}");

            BeforeReply?.Invoke();

            // Nothing goes on the wire if the sender did not ask for a reply
            if (Message.ReplyExpected)
            {
                await _primary.TryReplyAsync(new SecsMessage(reply.S, reply.F, false) { SecsItem = reply.SecsItem });
            }
            HasReplied = true;
        }

        /// <summary>
        /// Report a stream 9 error for this message. Only the equipment sends stream 9, the host aborts the message instead.
        /// </summary>
        public async Task Error(HsmsErrorCode code)
        {
            if (HasReplied) throw new InvalidOperationException($"Replied has already been set: {Message}");
            if (_link.IsHost)
            {
                await AbortAsync();
                return;
            }

            var error = new SecsMessage(9, (byte)code, false) { SecsItem = Item.B(_link.GetHeader(Message, _primary.Id)) };
            await _link.SendAsync(error);
            HasReplied = true;
        }
    }
}