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
        throw new NotImplementedException();
    }

    public bool ShouldContinue(
        DeflateRequestType requestType,
        NonFatalReturnCode returnCode,
        uint remainingInputBytes)
    {
        throw new NotImplementedException();
    }
}
