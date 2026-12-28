using System.Diagnostics.CodeAnalysis;

namespace ZLibWrapper.Deflate;

public record FullFlushAccessPointSpacer
{
    public int AccessPointByteInterval { get; init; }

    public FullFlushAccessPointSpacer(int AccessPointByteInterval)
    {
        this.AccessPointByteInterval = AccessPointByteInterval;
    }

    public static bool DecidePumps(
        int initialOffset,
        int initialCount,
        int bytesWrittenSinceLastAccessPoint,
        out PumpArguments first,
        [NotNullWhen(true)] out PumpArguments? second)
    {
        throw new NotImplementedException();
    }
}
