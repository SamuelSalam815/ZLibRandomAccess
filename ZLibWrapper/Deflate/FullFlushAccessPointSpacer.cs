using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace ZLibWrapper.Deflate;

public record FullFlushAccessPointSpacer
{
    public int AccessPointByteInterval { get; set; }

    public FullFlushAccessPointSpacer(int AccessPointByteInterval)
    {
        if (AccessPointByteInterval < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(AccessPointByteInterval), "AccessPointByteInterval must be positive");
        }
        this.AccessPointByteInterval = AccessPointByteInterval;
    }

    private static void ThrowIfNegative(int value, [CallerArgumentExpression(nameof(value))] string? paramName = null)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(paramName, $"{paramName} must be non-negative");
        }
    }

    private static PumpArguments PumpWith(
        int offest,
        int count,
        DeflateRequestType requestType)
    {
        return new PumpArguments(offest, count, new DeflateLogic(requestType));
    }

    public static bool DecidePumps(
        int initialOffset,
        int byteWriteCount,
        int bytesWrittenSinceLastAccessPoint,
        out PumpArguments first,
        [NotNullWhen(true)] out PumpArguments? second)
    {
        ThrowIfNegative(initialOffset);
        ThrowIfNegative(byteWriteCount);
        ThrowIfNegative(bytesWrittenSinceLastAccessPoint);

        second = null;
        if (byteWriteCount == 0)
        {
            first = default;
            return false;
        }
        throw new NotImplementedException();
    }
}
