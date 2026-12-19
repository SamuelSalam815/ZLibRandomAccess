using ZLibBindings.Constants;

namespace ZLibWrapper.zran;

/// <summary>
/// Builds an index from a gzip stream by decompressing it. The indexed stream
/// can then be accessed from each snapshot produced.
/// </summary>
/// <param name="stream">The compressed stream of bytes from a gzip file.</param>
/// <param name="snapshotInterval">The interval, in uncompressed bytes</param>
/// <param name="leaveOpen"></param>
public class GZipIndexBuildingStream(
    Stream stream,
    int snapshotInterval,
    bool leaveOpen = false)
    : Stream
{
    private bool _isDisposed;
    private int _totalBytesRead;
    private int _bytesUntilNextSnapshot = snapshotInterval;
    private readonly int _snapshotInterval = snapshotInterval;

    public List<StateSnapshot> SnapshotsInvoked { get; private set; } =[];

    private readonly ZLibInflateStream _stream = new(
        stream,
        leaveOpen,
        ZWindowBits.DefaultWindowSize | ZWindowBits.GZipStream,
        snapshotInterval);

    public override void Flush()
    {
        _stream.Flush();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        if(_bytesUntilNextSnapshot < count)
        {
            var firstRead = Read(buffer, offset, _bytesUntilNextSnapshot);
            var secondRead = Read(buffer, offset + firstRead, count - firstRead);
            return firstRead + secondRead;
        }

        var numBytesRead = _stream.Read(buffer, offset, count);
        _totalBytesRead += numBytesRead;
        _bytesUntilNextSnapshot -= numBytesRead;
        if (_bytesUntilNextSnapshot == 0)
        {
            SnapshotsInvoked.Add(new StateSnapshot(_totalBytesRead, Position, []));
            _bytesUntilNextSnapshot = _snapshotInterval;
        }
        return numBytesRead;
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    public override void SetLength(long value)
    {
        _stream.SetLength(value);
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        _stream.Write(buffer, offset, count);
    }

    public override bool CanRead => _stream.CanRead;
    public override bool CanSeek => false;
    public override bool CanWrite => _stream.CanWrite;
    public override long Length => _stream.Length;
    public override long Position
    {
        get => _stream.Position;
        set => _stream.Position = value;
    }

    protected override void Dispose(bool disposing)
    {
        if (!disposing || _isDisposed)
        {
            return;
        }

        _stream.Dispose();
        _isDisposed = true;
    }
}
