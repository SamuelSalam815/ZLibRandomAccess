using ZLibBindings.Constants;

namespace ZLibWrapper.Inflate;

public class GZipDecompressionStream : StreamWithLeaveOpenFlag
{
    private readonly Stream _inputStream;

    private readonly Inflater _inflater;

    public int DeflateBlockBoundaryCount => _inflater.DeflateBlockBoundaryCount;

    public GZipDecompressionStream(Stream inputStream, bool leaveOpen = false) : base(leaveOpen)
    {
        ArgumentNullException.ThrowIfNull(inputStream);
        if (!inputStream.CanRead)
        {
            throw new ArgumentException("The input stream must be readable.", nameof(inputStream));
        }

        _inputStream = inputStream;
        _inflater = new Inflater(
            inputStream,
            ZWindowBits.WindowSize32Kb | ZWindowBits.GZipStream);
    }

    public override void Flush()
    {
        ObjectDisposedException.ThrowIf(_inflater.IsDisposed, this);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_inflater.IsDisposed, this);
        return _inflater.Read(buffer);
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override bool CanRead => !_inflater.IsDisposed && _inputStream.CanRead;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    protected override void OnDisposeAndNotLeavingOpen()
    {
        _inputStream.Dispose();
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
