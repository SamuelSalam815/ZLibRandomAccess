using ZLibBindings.Constants;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Inflate;

public class InflateLogic
{
    public ZFlushValue GetFlushValue() => ZFlushValue.Z_BLOCK;

    public bool ShouldContinue(
        bool inputEnded,
        NonFatalReturnCode returnCode,
        int outputBytesProduced,
        int inputBytesBefore,
        int inputBytesAfter)
    {
        if (outputBytesProduced > 0 || DidStreamEnd(returnCode))
        {
            return false;
        }

        if (inputEnded)
        {
            throw new InvalidDataException("The gzip stream ended before the member was complete.");
        }

        if (inputBytesAfter != 0 && inputBytesBefore == inputBytesAfter)
        {
            throw new InvalidDataException(
                "The gzip stream could not make progress.");
        }

        return true;

    }

    public bool DidStreamEnd(NonFatalReturnCode returnCode)
    {
        return returnCode is NonFatalReturnCode.Z_STREAM_END;
    }

    public int GetBlockCountIncrement(int outputBytesProduced, ZDataType streamDataType)
    {
        var shouldIncrement = outputBytesProduced > 0 &&
                              streamDataType.HasFlag(ZDataType.Z_END_OF_BLOCK);
        return shouldIncrement ? 1 : 0;
    }
}
