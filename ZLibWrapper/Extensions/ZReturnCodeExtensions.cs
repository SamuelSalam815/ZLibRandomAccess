using ZLibBindings.Constants;
using ZLibBindings.State;

namespace ZLibWrapper.Extensions;

public static unsafe class ZReturnCodeExtensions
{
    public static void AssertIsOk(this ZReturnCode returnCode)
    {
        if (returnCode is ZReturnCode.Z_OK)
        {
            return;
        }

        throw new ZLibException(null, returnCode);
    }

    public static void AssertIs(
        this NonFatalReturnCode actual,
        NonFatalReturnCode expected)
    {
        if (actual != expected)
        {
            throw new ZLibException(
                $"Expected return code {expected}",
                (ZReturnCode)actual);
        }
    }

    public static void AssertIsOneOf(
        this NonFatalReturnCode actual,
        NonFatalReturnCode first,
        NonFatalReturnCode second)
    {
        if (actual != first && actual != second)
        {
            throw new ZLibException(
                $"Expected return code {first} or {second}",
                (ZReturnCode)actual);
        }
    }

    public static NonFatalReturnCode GuardAgainstFatalErrors(
        this ZReturnCode returnCode,
        z_stream_s* streamState
    )
    {
        switch (returnCode)
        {
            case ZReturnCode.Z_ERRNO:
            case ZReturnCode.Z_STREAM_ERROR:
            case ZReturnCode.Z_DATA_ERROR:
            case ZReturnCode.Z_MEM_ERROR:
            case ZReturnCode.Z_VERSION_ERROR:
                var errorMessage = (*streamState).GetErrorMessage();
                throw new ZLibException(errorMessage, returnCode);
            default:
                var cast = (NonFatalReturnCode)returnCode;
                return Enum.IsDefined(cast) ? cast : throw new ZLibException("Undefined non-fatal error code",  returnCode);
        }
    }
}
