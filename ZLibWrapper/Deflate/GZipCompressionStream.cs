using ZLibBindings.Constants;

namespace ZLibWrapper.Deflate;

public class GZipCompressionStream : StreamWithLeaveOpenFlag
{
    private const int DefaultOutputBufferSize = 1024;

    private readonly Deflater _deflater;

    private readonly Stream _outputStream;

    private readonly int? _accessPointByteInterval;

    private long _uncompressedBytesWritten;

    /// <summary>
    /// Raised after each full flush, once the compressed bytes up to the access
    /// point have been written to the output stream.
    /// </summary>
    public event EventHandler<AccessPointOffset>? AccessPointCreated;

    /// <param name="accessPointByteInterval">
    /// Uncompressed bytes between full flush access points, or
    /// <see langword="null"/> to never full flush.
    /// </param>
    /// <param name="outputBufferSize">
    /// Size in bytes of the buffer for compressed data, at least 7. An access
    /// point can have a repeated flush marker, which wastes a few bytes, if the
    /// compressed data between access points does not fit in the buffer.
    /// </param>
    public GZipCompressionStream(
        Stream outputStream,
        bool leaveOpen = false,
        int? accessPointByteInterval = null,
        int outputBufferSize = DefaultOutputBufferSize) :
        base(leaveOpen)
    {
        if (accessPointByteInterval is { } interval)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(interval);
        }

        _outputStream = outputStream;
        _deflater = new Deflater(outputStream, outputBufferSize);
        _accessPointByteInterval = accessPointByteInterval;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ObjectDisposedException.ThrowIf(_deflater.IsDisposed, this);
        _deflater.ThrowIfOutputFailed();
        var remaining = buffer.AsSpan(offset, count);
        while (!remaining.IsEmpty)
        {
            var (bytesToWrite, endsAtAccessPoint) = GetNextSegment(
                remaining.Length,
                _uncompressedBytesWritten,
                _accessPointByteInterval);
            var flushValue = endsAtAccessPoint
                ? ZFlushValue.Z_FULL_FLUSH
                : ZFlushValue.Z_NO_FLUSH;

            _deflater.Compress(remaining.Slice(0, bytesToWrite), flushValue);
            _uncompressedBytesWritten += bytesToWrite;
            remaining = remaining.Slice(bytesToWrite);

            if (endsAtAccessPoint)
            {
                OnAccessPointCreated();
            }
        }
    }

    private static (int BytesToWrite, bool EndsAtAccessPoint) GetNextSegment(
        int bytesRemaining,
        long uncompressedBytesWritten,
        int? accessPointByteInterval)
    {
        if (accessPointByteInterval is not { } interval)
        {
            return (bytesRemaining, false);
        }

        var bytesUntilAccessPoint = (int)(interval - uncompressedBytesWritten % interval);
        return bytesRemaining >= bytesUntilAccessPoint
            ? (bytesUntilAccessPoint, true)
            : (bytesRemaining, false);
    }

    private void OnAccessPointCreated()
    {
        AccessPointCreated?.Invoke(
            this,
            new AccessPointOffset(
                _uncompressedBytesWritten,
                _deflater.CompressedBytesWritten));
    }

    public override void Flush()
    {
        ObjectDisposedException.ThrowIf(_deflater.IsDisposed, this);
        _deflater.ThrowIfOutputFailed();
        // Input that zlib still holds stays there: a zlib flush would reduce
        // compression and make the output depend on when callers flush.
        _outputStream.Flush();
    }

    protected override void Dispose(bool isDisposing)
    {
        try
        {
            _deflater.Dispose();
        }
        finally
        {
            base.Dispose(isDisposing);
        }
    }

    protected override void OnDisposeAndNotLeavingOpen()
    {
        _outputStream.Dispose();
    }

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => !_deflater.IsDisposed;
    public override long Length => _outputStream.Length;

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new System.NotImplementedException();
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new System.NotImplementedException();
    }

    public override void SetLength(long value)
    {
        throw new System.NotImplementedException();
    }
}
