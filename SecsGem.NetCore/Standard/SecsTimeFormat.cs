namespace SecsGem.NetCore.Standard
{
    /// <summary>
    /// How times are sent, the numbers are the ones of the GEM constant TimeFormat
    /// </summary>
    public enum SecsTimeFormat
    {
        /// <summary>
        /// 12 characters, YYMMDDhhmmss
        /// </summary>
        Short = 0,

        /// <summary>
        /// 16 characters, YYYYMMDDhhmmsscc
        /// </summary>
        Long = 1,

        /// <summary>
        /// YYYY-MM-DDThh:mm:ss.sss and the time zone
        /// </summary>
        Extended = 2,
    }
}
