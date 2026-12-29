using SecsGem.NetCore.Connection;
using SecsGem.NetCore.Standard;
using SecsGem.NetCore.Error;

namespace SecsGem.NetCore.Handler.Common
{
    public abstract class SecsGemStreamHandler<TKernel>
    {
        public SecsGemRequestContext<TKernel> Context { get; set; }

        /// <summary>
        /// The reply when too many handlers run already, null for SxF0
        /// </summary>
        public virtual SecsValue? Busy => null;

        public abstract Task Execute();
    }

    public class SecsGemRequestContext<TKernel>
    {
        private readonly HsmsLink _link;

        private readonly HsmsRequest _request;

        public TKernel Kernel { get; }

        /// <summary>
        /// The message to handle. Read its body with Body?[i] and the SecsValue methods: a wrong shape throws SecsValueException,
        /// which the library answers with S9F7.
        /// </summary>
        public SecsMessage Message => _request.Message;

        /// <summary>
        /// Why the body can not be read at all, null if it can
        /// </summary>
        internal SecsValueException Malformed => _request.Malformed;

        private int _replied;

        public bool HasReplied => Volatile.Read(ref _replied) != 0;

        internal bool IsClosed => _link.IsClosed;

        internal SecsGemRequestContext(TKernel kernel, HsmsLink link, HsmsRequest request)
        {
            Kernel = kernel;
            _link = link;
            _request = request;
        }

        /// <summary>
        /// The one place that decides a message is answered, so it never is twice
        /// </summary>
        private void Claim()
        {
            if (Interlocked.Exchange(ref _replied, 1) != 0) throw new InvalidOperationException($"Replied has already been set: {Message}");
        }

        /// <summary>
        /// Reply with the next function of the same stream, without a body if it is null
        /// </summary>
        public Task ReplyAsync(SecsValue? body = null)
        {
            return SendReplyAsync(new SecsMessage(Message.S, (byte)(Message.F + 1), false) { Body = body });
        }

        /// <summary>
        /// Reply with SxF0
        /// </summary>
        public Task AbortAsync()
        {
            return SendReplyAsync(new SecsMessage(Message.S, 0, false));
        }

        internal async Task SendReplyAsync(SecsMessage reply)
        {
            Claim();
            // Nothing goes on the wire if the sender did not ask for a reply
            if (Message.ReplyExpected)
            {
                await _request.TryReplyAsync(new SecsMessage(reply.S, reply.F, false) { Body = reply.Body });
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
            var error = new SecsMessage(9, (byte)code, false) { Body = SecsValue.B(_link.GetHeader(_request.Raw, _request.Id)) };
            await _link.SendAsync(error);
        }
    }
}