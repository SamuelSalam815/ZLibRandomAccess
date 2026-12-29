using System.Diagnostics.CodeAnalysis;
using ZLibBindings.Constants;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

public readonly record struct DeflateLogic(DeflateRequestType RequestType)
{
    public ZFlushValue GetFlushValue()
    {
        return RequestType switch
        {
            DeflateRequestType.Write => ZFlushValue.Z_NO_FLUSH,
            DeflateRequestType.Close => ZFlushValue.Z_FINISH,
            DeflateRequestType.FullFlush => ZFlushValue.Z_FULL_FLUSH,
            _ => throw UnhandledRequestTypeException()
        };
    }

    public bool ShouldContinue(
        NonFatalReturnCode? returnCode,
        uint remainingInputBytes,
        uint remainingOutputBytes)
    {
        if (returnCode is null)
        {
            return true;
        }

        switch (RequestType)
        {
            case DeflateRequestType.Write or DeflateRequestType.FullFlush:
                if (returnCode is not NonFatalReturnCode.Z_OK)
                {
                    ThrowOnUnhandledReturnCode(returnCode.Value);
                }

                return remainingInputBytes > 0 || remainingOutputBytes == 0;
            case DeflateRequestType.Close:
                if (returnCode is not (NonFatalReturnCode.Z_OK
                    or NonFatalReturnCode.Z_STREAM_END))
                {
                    ThrowOnUnhandledReturnCode(returnCode.Value);
                }

                return returnCode is NonFatalReturnCode.Z_OK;
            default:
                throw UnhandledRequestTypeException();
        }
    }

    [DoesNotReturn]
    private void ThrowOnUnhandledReturnCode(NonFatalReturnCode returnCode)
    {
        throw new Exception(
            $"Unexpectedly encountered return code '{returnCode}' for request type '{RequestType}'!");
    }

    private Exception UnhandledRequestTypeException()
    {
        return new InvalidOperationException(
            $"Unexpectedly encountered request '{RequestType}' - are you using a default constructed instance?");
    }
}
