using ZLibWrapper.Deflate;

namespace ZLibWrapper.RandomAccess.FullFlush;

/// <summary>
/// A <see cref="GZipCompressionStream"/> that reports each access point it
/// creates, so a caller can build an index.
/// </summary>
public class GZipFullFlushAccessPointWritingStream : GZipCompressionStream
{
    /// <summary>
    /// Raised after the gzip header and after each full flush, once the compressed
    /// bytes up to the access point have been written to the output stream. The
    /// header is written by the first write, or by dispose if there was no write.
    /// </summary>
    public event EventHandler<AccessPointOffset>? AccessPointCreated;

    /// <inheritdoc cref="GZipCompressionStream(Stream, bool, int?, int)"/>
    public GZipFullFlushAccessPointWritingStream(
        Stream outputStream,
        bool leaveOpen = false,
        int? accessPointByteInterval = null,
        int outputBufferSize = DefaultOutputBufferSize) :
        base(outputStream, leaveOpen, accessPointByteInterval, outputBufferSize)
    {
    }

    private protected override void OnAccessPointCreated(GZipDeflater deflater)
    {
        AccessPointCreated?.Invoke(
            this,
            new AccessPointOffset(
                deflater.UncompressedBytesWritten,
                deflater.CompressedBytesWritten));
    }
}
