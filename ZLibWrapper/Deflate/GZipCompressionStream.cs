using ZLibBindings.Constants;

namespace ZLibWrapper.Deflate;

public class GZipCompressionStream : StreamWithLeaveOpenFlag
{
    protected const int DefaultOutputBufferSize = 1024;

    private readonly GZipDeflater _gzipDeflater;

    private readonly Stream _outputStream;

    private readonly int? _accessPointByteInterval;

    private bool _hasStartedHeader;

    /// <summary>
    /// Uncompressed bytes written so far. It is the total length after dispose.
    /// </summary>
    public long UncompressedBytesWritten => _gzipDeflater.UncompressedBytesWritten;

    /// <summary>
    /// Compresses without access points.
    /// </summary>
    /// <param name="outputBufferSize">
    /// Size in bytes of the buffer for compressed data, at least 7.
    /// </param>
    public GZipCompressionStream(
        Stream outputStream,
        bool leaveOpen = false,
        int outputBufferSize = DefaultOutputBufferSize) :
        this(outputStream, leaveOpen, null, outputBufferSize)
    {
    }

    /// <param name="accessPointByteInterval">
    /// Uncompressed bytes between full flush access points, or
    /// <see langword="null"/> to never full flush. Only a derived class can set
    /// it, because the points are only useful if the derived class handles
    /// <see cref="OnAccessPointCreated"/>.
    /// </param>
    /// <param name="outputBufferSize">
    /// Size in bytes of the buffer for compressed data, at least 7. An access
    /// point can have a repeated flush marker, which wastes a few bytes, if the
    /// compressed data between access points does not fit in the buffer.
    /// </param>
    protected GZipCompressionStream(
        Stream outputStream,
        bool leaveOpen,
        int? accessPointByteInterval,
        int outputBufferSize) :
        base(leaveOpen)
    {
        if (accessPointByteInterval is { } interval)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(interval);
        }

        _outputStream = outputStream;
        _gzipDeflater = new GZipDeflater(outputStream, outputBufferSize);
        _accessPointByteInterval = accessPointByteInterval;
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ObjectDisposedException.ThrowIf(_gzipDeflater.IsDisposed, this);
        _gzipDeflater.ThrowIfOutputFailed();
        var remaining = buffer.AsSpan(offset, count);
        WriteHeaderIfNotWritten();
        while (!remaining.IsEmpty)
        {
            var (bytesToWrite, doesSegmentEndAtAccessPoint) = GetNextSegment(
                remaining.Length,
                _gzipDeflater.UncompressedBytesWritten,
                _accessPointByteInterval);
            var segment = remaining[..bytesToWrite];
            remaining = remaining[bytesToWrite..];

            if (doesSegmentEndAtAccessPoint)
            {
                _gzipDeflater.Compress(segment, ZFlushValue.Z_FULL_FLUSH);
                OnAccessPointCreated(_gzipDeflater);
            }
            else
            {
                _gzipDeflater.Compress(segment, ZFlushValue.Z_NO_FLUSH);
            }
        }
    }

    private static (int BytesToWrite, bool DoesSegmentEndAtAccessPoint)
        GetNextSegment(
            int bytesRemaining,
            long uncompressedBytesWritten,
            int? accessPointByteInterval)
    {
        if (accessPointByteInterval is not { } interval)
        {
            return (bytesRemaining, false);
        }

        var bytesUntilAccessPoint =
            (int)(interval - uncompressedBytesWritten % interval);
        if (bytesRemaining >= bytesUntilAccessPoint)
        {
            return (bytesUntilAccessPoint, true);
        }
        else
        {
            return (bytesRemaining, false);
        }
    }

    private void WriteHeaderIfNotWritten()
    {
        if (_hasStartedHeader)
        {
            return;
        }

        _hasStartedHeader = true;
        _gzipDeflater.WriteHeader();
        OnAccessPointCreated(_gzipDeflater);
    }

    /// <summary>
    /// Called after the gzip header and after each full flush, once the compressed
    /// bytes up to the access point have been written to the output stream. The
    /// header is written by the first write, or by dispose if there was no write.
    /// The base implementation does nothing.
    /// </summary>
    /// <param name="deflater">
    /// The deflater, for the derived class to read what it needs. It is
    /// <see langword="private protected"/> because the deflater is internal.
    /// </param>
    private protected virtual void OnAccessPointCreated(GZipDeflater deflater)
    {
    }

    public override void Flush()
    {
        ObjectDisposedException.ThrowIf(_gzipDeflater.IsDisposed, this);
        _gzipDeflater.ThrowIfOutputFailed();
        _outputStream.Flush();
    }

    protected override void Dispose(bool isDisposing)
    {
        try
        {
            WriteHeaderIfNotWritten();
        }
        finally
        {
            try
            {
                _gzipDeflater.Dispose();
            }
            finally
            {
                base.Dispose(isDisposing);
            }
        }
    }

    protected override void OnDisposeAndNotLeavingOpen()
    {
        _outputStream.Dispose();
    }

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => !_gzipDeflater.IsDisposed;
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
