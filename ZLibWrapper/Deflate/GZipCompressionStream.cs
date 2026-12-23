using ZLibBindings;
using ZLibBindings.Constants;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

public unsafe class GZipCompressionStream : StreamWithLeaveOpenFlag
{
    private readonly ZStreamHandle _stream = new();

    private readonly byte[] _outputBuffer = GC.AllocateArray<byte>(1024, true);

    private byte* OutputBufferPtr
    {
        get
        {
            fixed (byte* result = _outputBuffer)
            {
                // this only makes sense because the output buffer is allocated as a pinned array
                return result;
            }
        }
    }

    private readonly Stream _outputStream;

    public GZipCompressionStream(Stream outputStream, bool leaveOpen = false) :
        base(leaveOpen)
    {
        _outputStream = outputStream;
        _stream.Stream->zalloc = null;
        _stream.Stream->zfree = null;
        _stream.Stream->opaque = null;
        var returnCode = ZLibLowLevelBindings.deflateInit2(
                _stream.Stream,
                ZCompressionLevel.Z_DEFAULT_COMPRESSION,
                ZDeflateCompressionMethod.Z_DEFLATED,
                ZWindowBits.WindowSize32Kb | ZWindowBits.GZipStream)
            .GuardAgainstFatalErrors(_stream.Stream);

        if (returnCode is not NonFatalReturnCode.Z_OK)
        {
            // todo: use a more speific exception type
            throw new Exception(
                $"Expected return code '{NonFatalReturnCode.Z_OK}' after initialization but got '{returnCode}' instead!");
        }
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
        // TODO: this serves as a range check, but this is a bit hacky
        _ = buffer.AsSpan(offset, count);
        // NOT fixing the span because I do not know whether fixing the span
        // would actually prevent the backing array from being moved
        fixed (byte* bufferPtr = buffer)
        {
            Pump(bufferPtr + offset, count, DeflateRequestType.Write);
        }
    }

    private void Pump(
        byte* inputBuffer,
        int inputBufferSize,
        DeflateRequestType requestType)
    {
        var logic = new DeflateLogicV2(requestType);
        _stream.SetInputBuffer(inputBuffer, inputBufferSize);
        NonFatalReturnCode? lastReturnCode = null;
        while (logic.ShouldContinue(lastReturnCode, _stream.Stream->avail_in))
        {
            _stream.SetOutputBuffer(OutputBufferPtr, _outputBuffer.Length);
            var flushValue = logic.GetFlushValue();
            lastReturnCode = ZLibLowLevelBindings
                .deflate(_stream.Stream, flushValue)
                .GuardAgainstFatalErrors(_stream.Stream);
            checked
            {
                var numberOfBytesWritten = (int)(_outputBuffer.Length - _stream.Stream->avail_out);
                _outputStream.Write(_outputBuffer, 0, numberOfBytesWritten);
            }
        }
    }

    public override bool CanRead { get; } = false;
    public override bool CanSeek { get; } = false;
    public override bool CanWrite => !_stream.IsClosed;
    public override long Length { get; }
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
