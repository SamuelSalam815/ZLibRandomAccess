namespace ZLibWrapper.Deflate;

public static class FullFlushAccessPointSpacer
{
    /// <summary>
    /// Decides how many of the <paramref name="bytesPending"/> bytes to pump
    /// before the next access point, and whether that pump writes the access
    /// point.
    /// </summary>
    /// <param name="accessPointByteInterval">
    /// Uncompressed bytes between access points, or <see langword="null"/>
    /// for no access points: the chunk is then all pending bytes as a
    /// write and <paramref name="bytesReadSinceAccessPoint"/> is ignored.
    /// </param>
    /// <param name="bytesReadSinceAccessPoint">
    /// <see cref="PumpChunk.BytesReadSinceAccessPoint"/> from the previous
    /// call, or 0 for the first call. Must be less than the interval.
    /// </param>
    /// <param name="bytesPending">Bytes the caller still has to pump.</param>
    public static PumpChunk DecideNextChunk(
        int? accessPointByteInterval,
        int bytesReadSinceAccessPoint,
        int bytesPending)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(bytesPending);
        if (accessPointByteInterval is not { } interval)
        {
            return new PumpChunk(bytesPending, DeflateRequestType.Write, 0);
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(interval);
        ArgumentOutOfRangeException.ThrowIfNegative(bytesReadSinceAccessPoint);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(
            bytesReadSinceAccessPoint,
            interval);

        var byteCount = Math.Min(
            bytesPending,
            interval - bytesReadSinceAccessPoint);
        var bytesReadAfterChunk = bytesReadSinceAccessPoint + byteCount;
        return bytesReadAfterChunk == interval
            ? new PumpChunk(byteCount, DeflateRequestType.FullFlush, 0)
            : new PumpChunk(
                byteCount,
                DeflateRequestType.Write,
                bytesReadAfterChunk);
    }
}
