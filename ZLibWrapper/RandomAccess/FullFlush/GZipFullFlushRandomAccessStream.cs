using ZLibBindings.Constants;
using ZLibWrapper.Inflate;
namespace ZLibWrapper.RandomAccess.FullFlush;

/// <summary>
/// Reads gzip data from any uncompressed offset. It starts at the closest earlier
/// access point, not at the start of the file. It does not check the gzip CRC.
/// </summary>
public class GZipFullFlushRandomAccessStream : StreamWithLeaveOpenFlag
{
    private readonly Stream _compressedStream;

    private readonly FullFlushAccessPointIndex _fullFlushAccessPoints;

    private readonly Inflater _inflater;

    private readonly byte[] _discardBuffer = new byte[4096];

    private long _position;

    // Null before the first read and after a failure, when the inflater must
    // restart from an access point.
    private long? _inflaterPosition;

    /// <param name="compressedStream">
    /// A seekable stream with the gzip data at position 0. Do not move it while
    /// this stream is in use.
    /// </param>
    /// <param name="fullFlushAccessPoints">
    /// The index of <paramref name="compressedStream"/>.
    /// </param>
    public GZipFullFlushRandomAccessStream(
        Stream compressedStream,
        FullFlushAccessPointIndex fullFlushAccessPoints,
        bool leaveOpen = false) :
        base(leaveOpen)
    {
        ArgumentNullException.ThrowIfNull(compressedStream);
        ArgumentNullException.ThrowIfNull(fullFlushAccessPoints);
        if (!compressedStream.CanRead || !compressedStream.CanSeek)
        {
            throw new ArgumentException(
                "The compressed stream must be readable and seekable.",
                nameof(compressedStream));
        }

        _compressedStream = compressedStream;
        _fullFlushAccessPoints = fullFlushAccessPoints;
        _inflater = new Inflater(
            compressedStream,
            ZWindowBits.RawDeflateStreamWindowSize32Kb);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_inflater.IsDisposed, this);
        if (buffer.IsEmpty || _position >= Length)
        {
            return 0;
        }

        var mustRestart = _inflaterPosition != _position;
        _inflaterPosition = null;
        if (mustRestart)
        {
            RestartInflaterAt(_position);
        }

        var bytesRead = _inflater.Read(buffer);
        ThrowIfDataEnded(bytesRead);
        _position += bytesRead;
        _inflaterPosition = _position;
        return bytesRead;
    }

    private void RestartInflaterAt(long target)
    {
        var accessPoint = _fullFlushAccessPoints.FindAtOrBefore(target);
        _inflater.StartAt(accessPoint);

        var bytesToDiscard = target - accessPoint.OffsetInUncompressedStream;
        while (bytesToDiscard > 0)
        {
            var maxBytesToRead =
                (int)Math.Min(_discardBuffer.Length, bytesToDiscard);
            var bytesRead = _inflater.Read(_discardBuffer.AsSpan(0, maxBytesToRead));
            ThrowIfDataEnded(bytesRead);
            bytesToDiscard -= bytesRead;
        }
    }

    private static void ThrowIfDataEnded(int bytesRead)
    {
        if (bytesRead == 0)
        {
            throw new InvalidDataException(
                "The compressed data is shorter than the length in the index.");
        }
    }

    public override long Length
    {
        get
        {
            ObjectDisposedException.ThrowIf(_inflater.IsDisposed, this);
            return _fullFlushAccessPoints.UncompressedLength;
        }
    }

    public override long Position
    {
        get
        {
            ObjectDisposedException.ThrowIf(_inflater.IsDisposed, this);
            return _position;
        }
        set
        {
            ObjectDisposedException.ThrowIf(_inflater.IsDisposed, this);
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            _position = value;
        }
    }

    /// <summary>
    /// Only records the new position. The next read moves to it.
    /// </summary>
    public override long Seek(long offset, SeekOrigin origin)
    {
        ObjectDisposedException.ThrowIf(_inflater.IsDisposed, this);
        var start = origin switch
        {
            SeekOrigin.Begin => 0,
            SeekOrigin.Current => _position,
            SeekOrigin.End => Length,
            _ => throw new ArgumentOutOfRangeException(nameof(origin)),
        };
        var target = checked(start + offset);
        if (target < 0)
        {
            throw new IOException("Cannot seek before the start of the stream.");
        }

        return _position = target;
    }

    public override void Flush()
    {
        ObjectDisposedException.ThrowIf(_inflater.IsDisposed, this);
    }

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) =>
        throw new NotSupportedException();

    public override bool CanRead => !_inflater.IsDisposed;
    public override bool CanSeek => !_inflater.IsDisposed;
    public override bool CanWrite => false;

    protected override void OnDisposeAndNotLeavingOpen()
    {
        _compressedStream.Dispose();
    }

    protected override void Dispose(bool disposing)
    {
        try
        {
            _inflater.Dispose();
        }
        finally
        {
            base.Dispose(disposing);
        }
    }
}
