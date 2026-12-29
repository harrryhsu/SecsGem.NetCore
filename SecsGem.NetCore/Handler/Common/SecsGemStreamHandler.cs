using Secs4Net;
using SecsGem.NetCore.Connection;
using SecsGem.NetCore.Enum;

namespace SecsGem.NetCore.Handler.Common
{
    public abstract class SecsGemStreamHandler<TKernel>
    {
        public SecsGemRequestContext<TKernel> Context { get; set; }

        /// <summary>
        /// The reply when too many handlers run already, null for SxF0
        /// </summary>
        public virtual Item Busy => null;

        public abstract Task Execute();
    }

    public class SecsGemRequestContext<TKernel>
    {
        private readonly HsmsLink _link;

        private readonly PrimaryMessageWrapper _primary;

        public TKernel Kernel { get; }

        public SecsMessage Message => _primary.PrimaryMessage;

        private int _replied;

        public bool HasReplied => Volatile.Read(ref _replied) != 0;

        internal bool IsClosed => _link.IsClosed;

        internal SecsGemRequestContext(TKernel kernel, HsmsLink link, PrimaryMessageWrapper primary)
        {
            Kernel = kernel;
            _link = link;
            _primary = primary;
        }

        /// <summary>
        /// The one place that decides a message is answered, so it never is twice
        /// </summary>
        private void Claim()
        {
            if (Interlocked.Exchange(ref _replied, 1) != 0) throw new InvalidOperationException($"Replied has already been set: {Message}");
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
            Claim();
            // Nothing goes on the wire if the sender did not ask for a reply
            if (Message.ReplyExpected)
            {
                await _primary.TryReplyAsync(new SecsMessage(reply.S, reply.F, false) { SecsItem = reply.SecsItem });
            }
        }

        /// <summary>
        /// Report a stream 9 error for this message. Only the equipment sends stream 9, the host aborts the message instead.
        /// </summary>
        public async Task Error(HsmsErrorCode code)
        {
            if (_link.IsHost)
            {
                await AbortAsync();
                return;
            }

            Claim();
            var error = new SecsMessage(9, (byte)code, false) { SecsItem = Item.B(_link.GetHeader(Message, _primary.Id)) };
            await _link.SendAsync(error);
        }
    }
}