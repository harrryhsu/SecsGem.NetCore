namespace SecsGem.NetCore.Standard
{
    public static class SECS_RESPONSE
    {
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

        public enum EAC
        {
            Ok = 0,

            OneOrMoreConstantDoNotExist,

            Busy,

            OneOrMoreValueOutOfRange
        }

        public enum DRACK
        {
            Ok = 0,

            OutOfSpace,

            InvalidFormat,

            AlreadyDefined,

            InvalidVid,
        }

        public enum LRACK
        {
            Ok = 0,

            OutOfSpace,

            InvalidFormat,

            OneOrMoreCeidAlreadyDefined,

            OneOrMoreCeidInvalid,

            OneOrMoreRptidInvalid,
        }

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