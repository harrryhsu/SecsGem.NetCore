using Secs4Net;
using SecsGem.NetCore.Connection;
using SecsGem.NetCore.Enum;

namespace SecsGem.NetCore.Handler.Common
{
    public abstract class SecsGemStreamHandler<TKernal>
    {
        public SecsGemRequestContext<TKernal> Context { get; set; }

        public abstract Task Execute();
    }

    public class SecsGemRequestContext<TKernal>
    {
        private readonly HsmsLink _link;

        private readonly PrimaryMessageWrapper _primary;

        public TKernal Kernel { get; }

        public SecsMessage Message => _primary.PrimaryMessage;

        public bool HasReplied { get; private set; }

        internal SecsGemRequestContext(TKernal kernel, HsmsLink link, PrimaryMessageWrapper primary)
        {
            Kernel = kernel;
            _link = link;
            _primary = primary;
        }

        /// <summary>
        /// Reply with the next function of the same stream
        /// </summary>
        public Task ReplyAsync(Item item = null)
        {
            return ReplyAsync((byte)(Message.F + 1), item);
        }

        /// <summary>
        /// Reply with SxF0
        /// </summary>
        public Task AbortAsync()
        {
            return ReplyAsync(0, null);
        }

        private async Task ReplyAsync(byte function, Item item)
        {
            if (HasReplied) throw new InvalidOperationException($"Replied has already been set: {Message}");

            // Nothing goes on the wire if the sender did not ask for a reply
            if (Message.ReplyExpected)
            {
                await _primary.TryReplyAsync(new SecsMessage(Message.S, function, false) { SecsItem = item });
            }
            HasReplied = true;
        }

        /// <summary>
        /// Report a stream 9 error for this message
        /// </summary>
        public async Task Error(HsmsErrorCode code)
        {
            if (HasReplied) throw new InvalidOperationException($"Replied has already been set: {Message}");

            var error = new SecsMessage(9, (byte)code, false) { SecsItem = Item.B(GetHeader()) };
            await _link.SendAsync(error);
            HasReplied = true;
        }

        private byte[] GetHeader()
        {
            var header = new MessageHeader
            {
                DeviceId = _link.DeviceId,
                ReplyExpected = Message.ReplyExpected,
                S = Message.S,
                F = Message.F,
                MessageType = MessageType.DataMessage,
                Id = _primary.Id
            };
            ReadOnlySpan<byte> bytes = header;
            return bytes.ToArray();
        }
    }
}