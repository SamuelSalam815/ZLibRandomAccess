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
            throw new ArgumentOutOfRangeException(
                nameof(AccessPointByteInterval),
                "AccessPointByteInterval must be positive");
        }

        this.AccessPointByteInterval = AccessPointByteInterval;
    }

    private static void ThrowIfNegative(
        int value,
        [CallerArgumentExpression(nameof(value))]
        string? paramName = null)
    {
        if (value < 0)
        {
            throw new ArgumentOutOfRangeException(
                paramName,
                $"{paramName} must be non-negative");
        }
    }

    public bool DecidePumps(
        int initialOffset,
        int byteWriteCount,
        int bytesWrittenSinceLastAccessPoint,
        out PumpArguments first,
        [NotNullWhen(true)] out PumpArguments? second)
    {
        ThrowIfNegative(initialOffset);
        ThrowIfNegative(byteWriteCount);
        ThrowIfNegative(bytesWrittenSinceLastAccessPoint);
        if (bytesWrittenSinceLastAccessPoint > AccessPointByteInterval)
        {
            throw new ArgumentOutOfRangeException(
                nameof(bytesWrittenSinceLastAccessPoint),
                $"{nameof(bytesWrittenSinceLastAccessPoint)} must not exceed " +
                nameof(AccessPointByteInterval));
        }

        checked
        {
            var byteOverflowCount = bytesWrittenSinceLastAccessPoint +
                byteWriteCount - AccessPointByteInterval;

            if (byteOverflowCount <= 0)
            {
                first = new PumpArguments(
                    initialOffset,
                    byteWriteCount,
                    DeflateRequestType.Write);
                second = null;
                return false;
            }

            first = new PumpArguments(
                initialOffset,
                byteWriteCount - byteOverflowCount,
                DeflateRequestType.FullFlush);
            second = new PumpArguments(
                initialOffset + first.Count,
                byteOverflowCount,
                DeflateRequestType.Write);
            return true;
        }
    }
}
