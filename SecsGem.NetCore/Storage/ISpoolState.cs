namespace SecsGem.NetCore.Storage
{
    /// <summary>
    /// Spooling as the host sees it in the standard variables, read only
    /// </summary>
    public interface ISpoolState
    {
        /// <summary>
        /// Messages are kept for the host instead of sent
        /// </summary>
        bool Active { get; }

        /// <summary>
        /// Messages kept now
        /// </summary>
        uint Count { get; }

        /// <summary>
        /// Messages to keep since spooling started, also the ones that did not fit
        /// </summary>
        uint Total { get; }

        /// <summary>
        /// When spooling started the last time, empty if it never did
        /// </summary>
        string StartTime { get; }

        /// <summary>
        /// When the spool got full, empty if it did not since spooling started
        /// </summary>
        string FullTime { get; }
    }
}
