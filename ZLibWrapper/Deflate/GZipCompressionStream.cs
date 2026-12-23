using System.Diagnostics;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using ZLibBindings;
using ZLibBindings.Constants;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

public unsafe class GZipCompressionStream : StreamWithLeaveOpenFlag
{
    private ZStreamHandle _stream = new();

    private Crc32 _crc = new();

    private const int OutputBufferSize = 1024;

    private readonly byte* _outputBuffer;

    private Span<byte> OutputBuffer =>
        new Span<byte>(_outputBuffer, OutputBufferSize);

    private DeflateStreamView StreamView => new(
        _stream.Stream->avail_in,
        _stream.Stream->avail_out);

    private readonly Stream _outputStream;

    public GZipCompressionStream(Stream outputStream, bool leaveOpen = false) :
        base(leaveOpen)
    {
        _outputStream = outputStream;
        _outputBuffer = (byte*)NativeMemory.AllocZeroed(OutputBufferSize);
        Init();
    }

    public override void Flush()
    {
        checked
        {
            var numberOfBytesToWrite =
                OutputBufferSize - _stream.Stream->avail_out;
            _outputStream.Write(
                new Span<byte>(_outputBuffer, (int)numberOfBytesToWrite));
            _stream.SetOutputBuffer(_outputBuffer, OutputBufferSize);
        }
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
        _crc.Append(buffer.AsSpan(offset, count));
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
        _stream.SetOutputBuffer(_outputBuffer, OutputBufferSize);
        for (NonFatalReturnCode? lastReturnCode = null;
             logic.ShouldContinue(lastReturnCode, _stream.Stream->avail_in);
             lastReturnCode = ZLibLowLevelBindings
                 .deflate(_stream.Stream, logic.GetFlushValue())
                 .GuardAgainstFatalErrors(_stream.Stream))
        {
            _outputStream.Write(
                new Span<byte>(
                    _outputBuffer,
                    (int)(OutputBufferSize - _stream.Stream->avail_out)));
            _stream.SetOutputBuffer(_outputBuffer, OutputBufferSize);
        }

        AssertCrcMatches();
    }

    private void AssertCrcMatches()
    {
        var zlibCrc = _stream.Stream->adler;
        var currentCrc = _crc.GetCurrentHashAsUInt32();
        if (zlibCrc != currentCrc)
        {
            throw new Exception();
        }
    }

    private void Init()
    {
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
            _stream.Dispose();
            NativeMemory.Free(_outputBuffer);
        }

        base.Dispose(isDisposing);
    }
}
