using ZLibBindings.Constants;

namespace ZLibWrapper.Extensions;

public enum NonFatalReturnCode
{
    Z_OK = ZReturnCode.Z_OK,

    Z_STREAM_END = ZReturnCode.Z_STREAM_END,

    Z_NEED_DICT = ZReturnCode.Z_NEED_DICT,

    Z_BUF_ERROR = ZReturnCode.Z_BUF_ERROR,
}
