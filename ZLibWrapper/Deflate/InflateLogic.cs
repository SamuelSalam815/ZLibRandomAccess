using ZLibBindings.Constants;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

public class InflateLogic
{
    public ZFlushValue GetFlushValue() => ZFlushValue.Z_NO_FLUSH;

    public bool ShouldContinue(
        NonFatalReturnCode? returnCode,
        uint remainingOutputBytes)
    {
        if (remainingOutputBytes == 0)
        {
            return false;
        }

        return returnCode switch
        {
            null or NonFatalReturnCode.Z_OK => true,
            NonFatalReturnCode.Z_STREAM_END => false,
            _ => throw new Exception(
                $"Unexpectedly encountered return code '{returnCode}'!")
        };
    }

    public bool DidStreamEnd(NonFatalReturnCode returnCode)
    {
        return returnCode is NonFatalReturnCode.Z_STREAM_END;
    }
}
