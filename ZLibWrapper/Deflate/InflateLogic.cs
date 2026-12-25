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
        return returnCode is NonFatalReturnCode.Z_OK &&
               remainingOutputBytes > 0;
    }
}
