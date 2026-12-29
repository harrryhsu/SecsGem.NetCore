using Secs4Net;
using SecsGem.NetCore.Error;

namespace SecsGem.NetCore.Connection
{
    using RawMessage = Secs4Net.SecsMessage;

    /// <summary>
    /// A primary message from the other side, read once into a SecsMessage
    /// </summary>
    internal sealed class HsmsRequest
    {
        private readonly PrimaryMessageWrapper _primary;

        public HsmsRequest(PrimaryMessageWrapper primary)
        {
            _primary = primary;
            try
            {
                Message = HsmsLink.ToMessage(primary.PrimaryMessage);
            }
            catch (SecsValueException ex)
            {
                Message = HsmsLink.ToHeader(primary.PrimaryMessage);
                Malformed = ex;
            }
        }

        public SecsMessage Message { get; }

        /// <summary>
        /// Why the body can not be read, null if it can
        /// </summary>
        public SecsValueException Malformed { get; }

        public int Id => _primary.Id;

        public RawMessage Raw => _primary.PrimaryMessage;

        public async Task TryReplyAsync(SecsMessage reply) => await _primary.TryReplyAsync(HsmsLink.ToRaw(reply));
    }
}
