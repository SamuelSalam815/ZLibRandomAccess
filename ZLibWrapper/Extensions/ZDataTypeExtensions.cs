using ZLibBindings.Constants;

namespace ZLibWrapper.Extensions;

public static class ZDataTypeExtensions
{
    /// <summary>
    /// After an inflate call, the number of bits (0 to 7) in the last consumed
    /// byte that zlib has not used.
    /// </summary>
    public static int GetUnusedBitCount(this ZDataType dataType)
    {
        // inflate stores this count in the low bits, below its flags.
        const int unusedBitCountMask = 0b111;
        return (int)dataType & unusedBitCountMask;
    }
}
