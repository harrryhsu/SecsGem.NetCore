namespace SecsGem.NetCore.Storage
{
    /// <summary>
    /// A spooled message as it was kept. Body is the encoded item, null if the message had none.
    /// </summary>
    public sealed record SpooledMessage(long Id, byte Stream, byte Function, bool ReplyExpected, byte[] Body);

    /// <summary>
    /// Where the equipment keeps what the host configured and the spooled messages, see SecsGemOption.Storage.
    /// Calls can come from several threads at once. SetSetting is called inside of Feature.Edit, which throws and changes nothing if it does.
    /// If a call throws while a message is handled, the host gets an error and the error is reported.
    /// Calls after Dispose must not throw: the server may still finish a message while it stops.
    /// </summary>
    public interface ISecsGemStorage : IDisposable
    {
        /// <returns>The JSON set for the key, null if nothing</returns>
        string GetSetting(string key);

        /// <param name="json">One part of what the host configured, such as the reports</param>
        void SetSetting(string key, string json);

        long CountSpool();

        /// <returns>Total length of the bodies of the spooled messages</returns>
        long GetSpoolBytes();

        /// <returns>Time of the oldest spooled message, null if there is none</returns>
        string GetSpoolStart();

        /// <summary>
        /// Keep a message after the others, with an id larger than any before
        /// </summary>
        void AddSpool(string time, byte stream, byte function, bool replyExpected, byte[] body);

        /// <returns>The oldest spooled message, null if there is none</returns>
        SpooledMessage PeekSpool();

        /// <returns>False if there was no message with the id</returns>
        bool RemoveSpool(long id);

        void ClearSpool();
    }
}
