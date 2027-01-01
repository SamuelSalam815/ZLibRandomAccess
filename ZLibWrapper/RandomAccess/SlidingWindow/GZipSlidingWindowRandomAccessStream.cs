using ZLibWrapper.Inflate;

namespace ZLibWrapper.RandomAccess.SlidingWindow;

/// <summary>
/// Reads gzip data from any uncompressed offset, starting at the closest earlier
/// sliding window access point. The inflater resets, is primed with the point's
/// partial byte (inflatePrime), then gets its window (inflateSetDictionary).
/// </summary>
public class GZipSlidingWindowRandomAccessStream : GZipRandomAccessStream<SlidingWindowAccessPointIndex>
{
    /// <param name="compressedStream">
    /// A seekable stream with the gzip data at position 0. Do not move it while
    /// this stream is in use.
    /// </param>
    /// <param name="accessPoints">
    /// The index of <paramref name="compressedStream"/>.
    /// </param>
    public GZipSlidingWindowRandomAccessStream(
        Stream compressedStream,
        SlidingWindowAccessPointIndex accessPoints,
        bool leaveOpen = false) :
        base(compressedStream, accessPoints, leaveOpen)
    {
    }

    private protected override long StartInflaterAtAccessPointBefore(
        SlidingWindowAccessPointIndex accessPoints,
        Inflater inflater,
        long target)
    {
        var accessPoint = accessPoints.FindAtOrBefore(target);
        inflater.StartAt(accessPoint);
        return accessPoint.OffsetInUncompressedStream;
    }
}
