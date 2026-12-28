namespace ZLibWrapper.Deflate;

public static class FullFlushAccessPointSpacer
{
    /// <summary>
    /// Decides how many of the <paramref name="bytesAvailable"/> bytes to pump
    /// before the next access point, and whether that pump writes the access
    /// point.
    /// </summary>
    /// <param name="accessPointByteInterval">
    /// Uncompressed bytes between access points.
    /// </param>
    /// <param name="bytesReadSinceAccessPoint">
    /// <see cref="PumpChunk.BytesReadSinceAccessPoint"/> from the previous
    /// call, or 0 for the first call. Must be less than the interval.
    /// </param>
    /// <param name="bytesAvailable">Bytes the caller still has to pump.</param>
    public static PumpChunk NextChunk(
        int accessPointByteInterval,
        int bytesReadSinceAccessPoint,
        int bytesAvailable)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            accessPointByteInterval);
        ArgumentOutOfRangeException.ThrowIfNegative(bytesReadSinceAccessPoint);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(
            bytesReadSinceAccessPoint,
            accessPointByteInterval);
        ArgumentOutOfRangeException.ThrowIfNegative(bytesAvailable);

        var byteCount = Math.Min(
            bytesAvailable,
            accessPointByteInterval - bytesReadSinceAccessPoint);
        var bytesReadAfterChunk = bytesReadSinceAccessPoint + byteCount;
        return bytesReadAfterChunk == accessPointByteInterval
            ? new PumpChunk(byteCount, DeflateRequestType.FullFlush, 0)
            : new PumpChunk(
                byteCount,
                DeflateRequestType.Write,
                bytesReadAfterChunk);
    }
}
