using ZLibBindings;
using ZLibBindings.Constants;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Inflate;

public unsafe class GZipDecompressionStream : StreamWithLeaveOpenFlag
{
    private readonly Stream _inputStream;
    private readonly ZStreamHandle _stream = new();
    private readonly byte[] _inputBuffer = GC.AllocateArray<byte>(1024, true);

    private int _inputBytesConsumed;

    private int _inputBytesAvailable;

    private bool _isFinished;

    private bool _isDisposed;

    public int DeflateBlockBoundaryCount { get; private set; } = 0;

    public GZipDecompressionStream(Stream inputStream, bool leaveOpen = false) : base(leaveOpen)
    {
        ArgumentNullException.ThrowIfNull(inputStream);
        if (!inputStream.CanRead)
        {
            throw new ArgumentException("The input stream must be readable.", nameof(inputStream));
        }

        _inputStream = inputStream;
        ZLibLowLevelBindings.inflateInit2(
            _stream.Stream,
            ZWindowBits.WindowSize32Kb | ZWindowBits.GZipStream).AssertIsOk();
    }

    public override void Flush()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
        if (buffer.IsEmpty || _isFinished)
        {
            return 0;
        }

        var logic = new InflateLogic();
        fixed (byte* outputBufferPtr = buffer)
        fixed (byte* inputBufferPtr = _inputBuffer)
        {
            var shouldContinue = true;
            var outputBytesProduced = 0;
            while (shouldContinue)
            {
                var inputEnded = _inputBytesAvailable == 0 && !ReadInput();
                var inputBytesAvailableBefore = _inputBytesAvailable;
                _stream.SetInputBuffer(inputBufferPtr + _inputBytesConsumed, _inputBytesAvailable);
                _stream.SetOutputBuffer(outputBufferPtr, buffer.Length);
                var returnCode = ZLibLowLevelBindings.inflate(_stream.Stream, logic.GetFlushValue())
                    .GuardAgainstFatalErrors(_stream.Stream);
                _inputBytesAvailable = (int)_stream.Stream->avail_in;
                var inputBytesConsumed = inputBytesAvailableBefore - _inputBytesAvailable;
                outputBytesProduced = buffer.Length - (int)_stream.Stream->avail_out;
                _inputBytesConsumed += inputBytesConsumed;
                _isFinished = logic.DidStreamEnd(returnCode);
                shouldContinue = logic.ShouldContinue(
                    inputEnded,
                    returnCode,
                    outputBytesProduced,
                    inputBytesAvailableBefore,
                    _inputBytesAvailable);
                DeflateBlockBoundaryCount += logic.GetBlockBoundaryIncrement(_stream.Stream->_zDataType);
            }

            return outputBytesProduced;
        }
    }

    private bool ReadInput()
    {
        _inputBytesConsumed = 0;
        _inputBytesAvailable = _inputStream.Read(_inputBuffer, 0, _inputBuffer.Length);
        return _inputBytesAvailable > 0;
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override bool CanRead => !_isDisposed && _inputStream.CanRead;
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
        if (!disposing || _isDisposed)
        {
            base.Dispose(disposing);
            return;
        }

        _isDisposed = true;
        try
        {
            if (!_stream.IsClosed)
            {
                ZLibLowLevelBindings.inflateEnd(_stream.Stream).AssertIsOk();
            }
        }
        finally
        {
            _stream.Dispose();
            base.Dispose(disposing);
        }
    }
}
