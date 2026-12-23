using System.Diagnostics.CodeAnalysis;
using ZLibBindings.Constants;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

public enum DeflateRequestType : byte
{
    Uninitialized,

    Write,

    Close
}

public readonly record struct DeflateLogicV2(DeflateRequestType RequestType)
{
    public ZFlushValue GetFlushValue()
    {
        return RequestType switch
        {
            DeflateRequestType.Write => ZFlushValue.Z_NO_FLUSH,
            DeflateRequestType.Close => ZFlushValue.Z_FINISH,
            _ => throw UnhandledRequestTypeException()
        };
    }

    public bool ShouldContinue(
        NonFatalReturnCode? returnCode,
        uint remainingInputBytes)
    {
        if (returnCode is null)
        {
            return true;
        }

        switch (RequestType)
        {
            case DeflateRequestType.Write:
                if (returnCode is not NonFatalReturnCode.Z_OK)
                {
                    ThrowOnUnhandledReturnCode(returnCode.Value);
                }

                return remainingInputBytes > 0;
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
