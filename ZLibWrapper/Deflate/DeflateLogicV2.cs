using ZLibBindings.Constants;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

public enum DeflateRequestType : byte
{
    Write = 0,

    Close = 1
}

public readonly record struct DeflateLogicV2(DeflateRequestType RequestType)
{
    public ZFlushValue GetFlushValue()
    {
        return RequestType switch
        {
            DeflateRequestType.Write => ZFlushValue.Z_NO_FLUSH,
            DeflateRequestType.Close => ZFlushValue.Z_FINISH,
            _ => throw new ArgumentOutOfRangeException(
                nameof(RequestType),
                RequestType,
                null)
        };
    }

    public bool ShouldContinue(
        NonFatalReturnCode returnCode,
        uint remainingInputBytes)
    {
        switch (RequestType)
        {
            case DeflateRequestType.Write:
                if (returnCode is not NonFatalReturnCode.Z_OK)
                {
                    throw new Exception();
                }

                return remainingInputBytes > 0;
            case DeflateRequestType.Close:
                if (returnCode is not (NonFatalReturnCode.Z_OK
                    or NonFatalReturnCode.Z_STREAM_END))
                {
                    throw new Exception();
                }

                return returnCode is NonFatalReturnCode.Z_OK;
            default:
                throw new NotImplementedException();
        }
    }
}
