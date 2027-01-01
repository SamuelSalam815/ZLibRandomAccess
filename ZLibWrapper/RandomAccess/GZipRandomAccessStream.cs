using ZLibBindings.Constants;
using ZLibWrapper.Inflate;
namespace ZLibWrapper.RandomAccess;

/// <summary>
/// Reads gzip data from any uncompressed offset. It starts at the closest earlier
/// access point, not at the start of the file. It does not check the gzip CRC.
/// A derived class says how to start the inflater at an access point of its index
/// type.
/// </summary>
/// <typeparam name="TIndex">The kind of access point index.</typeparam>
public abstract class GZipRandomAccessStream<TIndex> : StreamWithLeaveOpenFlag
    where TIndex : IAccessPointIndex
{
    private readonly Stream _compressedStream;

    private readonly TIndex _accessPoints;

    private readonly Inflater _inflater;

    private readonly byte[] _discardBuffer = new byte[4096];

    private long _position;

    // The value of _position when the last read finished. If _position differs,
    // something moved it, so the inflater must restart from an access point. Null
    // before the first read and after a failed read.
    private long? _positionAfterLastRead;

    /// <param name="compressedStream">
    /// A seekable stream with the gzip data at position 0. Do not move it while
    /// this stream is in use.
    /// </param>
    /// <param name="accessPoints">
    /// The index of <paramref name="compressedStream"/>.
    /// </param>
    protected GZipRandomAccessStream(
        Stream compressedStream,
        TIndex accessPoints,
        bool leaveOpen = false) :
        base(leaveOpen)
    {
        ArgumentNullException.ThrowIfNull(compressedStream);
        ArgumentNullException.ThrowIfNull(accessPoints);
        if (!compressedStream.CanRead || !compressedStream.CanSeek)
        {
            throw new ArgumentException(
                "The compressed stream must be readable and seekable.",
                nameof(compressedStream));
        }

        _compressedStream = compressedStream;
        _accessPoints = accessPoints;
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

        var mustRestart = _positionAfterLastRead != _position;
        _positionAfterLastRead = null;
        if (mustRestart)
        {
            RestartInflaterAt(_position);
        }

        var bytesRead = _inflater.Read(buffer);
        ThrowIfDataEnded(bytesRead);
        _position += bytesRead;
        _positionAfterLastRead = _position;
        return bytesRead;
    }

    private void RestartInflaterAt(long target)
    {
        var startOffset = StartInflaterAtAccessPointBefore(_accessPoints, _inflater, target);

        var bytesToDiscard = target - startOffset;
        while (bytesToDiscard > 0)
        {
            var maxBytesToRead =
                (int)Math.Min(_discardBuffer.Length, bytesToDiscard);
            var bytesRead = _inflater.Read(_discardBuffer.AsSpan(0, maxBytesToRead));
            ThrowIfDataEnded(bytesRead);
            bytesToDiscard -= bytesRead;
        }
    }

    /// <summary>
    /// Sets up <paramref name="inflater"/> at the latest access point in
    /// <paramref name="accessPoints"/> at or before <paramref name="target"/>:
    /// reset, then prime with the point's partial byte and set its window if the
    /// kind of point needs them. The caller then inflates from there, discarding
    /// output, up to the target.
    /// </summary>
    /// <returns>The uncompressed offset of that access point.</returns>
    private protected abstract long StartInflaterAtAccessPointBefore(
        TIndex accessPoints,
        Inflater inflater,
        long target);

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
            return _accessPoints.UncompressedLength;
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
