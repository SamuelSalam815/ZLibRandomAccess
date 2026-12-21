using ZLibBindings.Constants;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

public enum DeflateRequestType : byte
{
    Write = 0,

    Close = 1
}

public struct DeflateLogicV2
{
    public ZFlushValue GetFlushValue(DeflateRequestType requestType)
    {
        return requestType switch
        {
            DeflateRequestType.Write => ZFlushValue.Z_NO_FLUSH,
            DeflateRequestType.Close => ZFlushValue.Z_FINISH,
            _ => throw new ArgumentOutOfRangeException(
                nameof(requestType),
                requestType,
                null)
        };
    }

    public bool ShouldContinue(
        DeflateRequestType requestType,
        NonFatalReturnCode returnCode,
        uint remainingInputBytes)
    {
        switch (requestType)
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
