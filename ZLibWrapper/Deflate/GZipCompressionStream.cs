using ZLibBindings;
using ZLibBindings.Constants;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

public unsafe class GZipCompressionStream : StreamWithLeaveOpenFlag
{
    private readonly ZStreamHandle _stream = new();

    private readonly byte[] _outputBuffer = GC.AllocateArray<byte>(1024, true);

    private readonly Stream _outputStream;

    public GZipCompressionStream(Stream outputStream, bool leaveOpen = false) :
        base(leaveOpen)
    {
        _outputStream = outputStream;
        ZLibLowLevelBindings.deflateInit2(
                _stream.Stream,
                ZCompressionLevel.Z_DEFAULT_COMPRESSION,
                ZDeflateCompressionMethod.Z_DEFLATED,
                ZWindowBits.WindowSize32Kb | ZWindowBits.GZipStream)
            .AssertIsOk();
    }

    public override void Flush()
    {
        _outputStream.Flush();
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

    public override void Write(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        fixed (byte* bufferPtr = buffer.AsSpan(offset, count))
        {
            Pump(bufferPtr, count, DeflateRequestType.Write);
        }
    }

    private void Pump(
        byte* inputBuffer,
        int inputBufferSize,
        DeflateRequestType requestType)
    {
        var logic = new DeflateLogic(requestType);
        _stream.SetInputBuffer(inputBuffer, inputBufferSize);
        NonFatalReturnCode? lastReturnCode = null;
        fixed (byte* outputBufferPtr = _outputBuffer)
        {
            while (logic.ShouldContinue(
                       lastReturnCode,
                       _stream.Stream->avail_in))
            {
                _stream.SetOutputBuffer(outputBufferPtr, _outputBuffer.Length);
                var flushValue = logic.GetFlushValue();
                lastReturnCode = ZLibLowLevelBindings
                    .deflate(_stream.Stream, flushValue)
                    .GuardAgainstFatalErrors(_stream.Stream);
                checked
                {
                    var numberOfBytesWritten = (int)(_outputBuffer.Length -
                        _stream.Stream->avail_out);
                    _outputStream.Write(_outputBuffer, 0, numberOfBytesWritten);
                }
            }
        }
    }

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => !_stream.IsClosed;
    public override long Length => _outputStream.Length;
    public override long Position { get; set; }

    protected override void OnDisposeAndNotLeavingOpen()
    {
        _outputStream.Dispose();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (!_stream.IsClosed)
        {
            Pump(null, 0, DeflateRequestType.Close);
            ZLibLowLevelBindings.deflateEnd(_stream.Stream);
            _stream.Dispose();
        }

        base.Dispose(isDisposing);
    }
}
