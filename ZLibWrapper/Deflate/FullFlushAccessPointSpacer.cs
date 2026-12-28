using System.Diagnostics.CodeAnalysis;

namespace ZLibWrapper.Deflate;

public record FullFlushAccessPointSpacer
{
    public int AccessPointByteInterval { get; set; }

    public FullFlushAccessPointSpacer(int AccessPointByteInterval)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(AccessPointByteInterval);

        this.AccessPointByteInterval = AccessPointByteInterval;
    }

    public bool DecidePumps(
        int initialOffset,
        int byteWriteCount,
        int bytesWrittenSinceLastAccessPoint,
        out PumpArguments first,
        [NotNullWhen(true)] out PumpArguments? second)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(initialOffset);
        ArgumentOutOfRangeException.ThrowIfNegative(byteWriteCount);
        ArgumentOutOfRangeException.ThrowIfNegative(
            bytesWrittenSinceLastAccessPoint);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            bytesWrittenSinceLastAccessPoint,
            AccessPointByteInterval);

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
