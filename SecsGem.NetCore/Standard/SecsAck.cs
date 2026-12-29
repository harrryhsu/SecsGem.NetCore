namespace SecsGem.NetCore
{
    /// <summary>
    /// Ack codes from SEMI E5, one enum per data item, named as in the standard
    /// </summary>
    public static class SecsAck
    {
        /// <summary>
        /// Answer to a process program load inquire, S7F2
        /// </summary>
        public enum PPGNT
        {
            Ok = 0,

            AlreadyHave,

            NoSpace,

            InvalidPPID,

            Busy,

            WillNotAccept,

            OtherError
        }

        /// <summary>
        /// Answer to a process program send or delete, S7F4 and S7F18
        /// </summary>
        public enum ACKC7
        {
            Accept = 0,

            PermissionNotGranted,

            LengthError,

            MatrixOverflow,

            PPIDNotFound,

            UnSupportedMode,

            AsyncCompletion,

            StorageLimitError
        }

        /// <summary>
        /// Answer to new equipment constants, S2F16
        /// </summary>
        public enum EAC
        {
            Ok = 0,

            OneOrMoreConstantDoNotExist,

            Busy,

            OneOrMoreValueOutOfRange
        }

        /// <summary>
        /// Answer to a report definition, S2F34
        /// </summary>
        public enum DRACK
        {
            Ok = 0,

            OutOfSpace,

            InvalidFormat,

            AlreadyDefined,

            InvalidVid,
        }

        /// <summary>
        /// Answer to linking reports to events, S2F36
        /// </summary>
        public enum LRACK
        {
            Ok = 0,

            OutOfSpace,

            InvalidFormat,

            OneOrMoreCeidAlreadyDefined,

            OneOrMoreCeidInvalid,

            OneOrMoreRptidInvalid,
        }

        /// <summary>
        /// Answer to a remote command, S2F42 and S2F50
        /// </summary>
        public enum HCACK
        {
            Ok = 0,

            InvalidCommand,

            CannotDoNow,

            ParameterError,

            AsyncCompletion,

            Rejected,

            InvalidObject
        }

        /// <summary>
        /// What is wrong with a parameter of a command
        /// </summary>
        public enum CPACK
        {
            UnknownName = 1,

            InvalidValue,

            InvalidFormat
        }

        /// <summary>
        /// Answer to a terminal display, S10F2, S10F4, S10F6 and S10F10
        /// </summary>
        public enum ACKC10
        {
            Accepted = 0,

            WillNotBeDisplayed,

            NotAvailable
        }

        /// <summary>
        /// Answer to a trace, S2F24
        /// </summary>
        public enum TIAACK
        {
            Ok = 0,

            TooManyVariables,

            TooManyTraces,

            InvalidPeriod,

            UnknownVariable,

            InvalidGroupSize
        }

        /// <summary>
        /// Why a stream can not be spooled, S2F44
        /// </summary>
        public enum STRACK
        {
            NotAllowed = 1,

            UnknownStream,

            UnknownFunction,

            SecondaryFunction
        }

        /// <summary>
        /// Answer to the request for spooled messages, S6F24
        /// </summary>
        public enum RSDA
        {
            Ok = 0,

            Busy,

            NoSpooledData
        }
    }
}
