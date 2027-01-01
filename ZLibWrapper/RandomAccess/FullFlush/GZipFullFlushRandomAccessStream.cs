using ZLibWrapper.Inflate;

namespace ZLibWrapper.RandomAccess.FullFlush;

/// <summary>
/// Reads gzip data from any uncompressed offset, starting at the closest earlier
/// full flush access point. The inflater resets and reads raw deflate from there.
/// </summary>
public class GZipFullFlushRandomAccessStream : GZipRandomAccessStream<FullFlushAccessPointIndex>
{
    /// <param name="compressedStream">
    /// A seekable stream with the gzip data at position 0. Do not move it while
    /// this stream is in use.
    /// </param>
    /// <param name="accessPoints">
    /// The index of <paramref name="compressedStream"/>.
    /// </param>
    public GZipFullFlushRandomAccessStream(
        Stream compressedStream,
        FullFlushAccessPointIndex accessPoints,
        bool leaveOpen = false) :
        base(compressedStream, accessPoints, leaveOpen)
    {
    }

    private protected override long StartInflaterAtAccessPointBefore(
        FullFlushAccessPointIndex accessPoints,
        Inflater inflater,
        long target)
    {
        var accessPoint = accessPoints.FindAtOrBefore(target);
        inflater.StartAt(accessPoint);
        return accessPoint.OffsetInUncompressedStream;
    }
}
