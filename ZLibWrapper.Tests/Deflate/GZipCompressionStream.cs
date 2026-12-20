using System;
using System.IO;
using System.Runtime.InteropServices;
using ZLibBindings;
using ZLibBindings.Constants;
using ZLibBindings.State;
using ZLibWrapper.Deflate;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Tests.Deflate;

public unsafe class GZipCompressionStream : StreamWithLeaveOpenFlag
{
    private DeflateLogic _logic;

    private DeflateCallResult? _lastDeflateCallResult = null;

    private z_stream_s* _stream;

    private const int OutputBufferSize = 1024;

    private readonly byte* _outputBuffer;

    private Span<byte> OutputBuffer =>
        new Span<byte>(_outputBuffer, OutputBufferSize);

    private DeflateStreamView StreamView => new(
        _stream->avail_in,
        _stream->avail_out);

    private readonly Stream _outputStream;

    public GZipCompressionStream(Stream outputStream, bool leaveOpen = false) :
        base(leaveOpen)
    {
        _outputStream = outputStream;
        _stream = (z_stream_s*)Marshal.AllocHGlobal(sizeof(z_stream_s));
        _outputBuffer = (byte*)Marshal.AllocHGlobal(OutputBufferSize);
    }

    public override void Flush()
    {
        throw new System.NotImplementedException();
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
        DeflateLogicDecision result;

        do
        {
            result = _logic.Decide(_lastDeflateCallResult, StreamView, false);
            _logic = result.NewLogic;
            if (result.Action.TryGetBookKeeping(out var bookKeeping))
            {
                switch (bookKeeping)
                {
                    case BookKeepingAction.Initialize:
                        ExecuteInitialize();
                        continue;
                    case BookKeepingAction.Throw:
                    case BookKeepingAction.MakeRoomInInputBuffer:
                    case BookKeepingAction.MakeRoomInOutputBuffer:
                    case BookKeepingAction.Complete:
                    default:
                        throw new NotImplementedException();
                }
            }

            if( result.Action.TryGetDeflate(out var flushValue))
            {
                var returnCode = ZLibLowLevelBindings.deflate(
                    _stream,
                    flushValue.Value).GuardAgainstFatalErrors(_stream);
                _lastDeflateCallResult = new DeflateCallResult(flushValue.Value, returnCode);
            }

        } while (result.Action !=
                 DeflateAction.BookKeep(
                     BookKeepingAction.MakeRoomInInputBuffer));

    }

    private void ExecuteInitialize()
    {
        _stream->zalloc = null;
        _stream->zfree = null;
        _stream->opaque = null;
        ZLibLowLevelBindings.deflateInit2(
                _stream,
                ZCompressionLevel.Z_DEFAULT_COMPRESSION,
                ZDeflateCompressionMethod.Z_DEFLATED,
                ZWindowBits.WindowSize32Kb | ZWindowBits.GZipStream)
            .GuardAgainstFatalErrors(_stream);
    }

    public override bool CanRead { get; } = false;
    public override bool CanSeek { get; } = false;
    public override bool CanWrite =>
        _logic.State is not (DeflateLogicState.Finished
            or DeflateLogicState.Finishing);
    public override long Length { get; }
    public override long Position { get; set; }

    protected override void OnDisposeAndNotLeavingOpen()
    {
        _outputStream.Dispose();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (_stream != null)
        {
            Marshal.FreeHGlobal((nint)_stream);
            Marshal.FreeHGlobal((nint)_outputBuffer);
            _stream = null;
        }

        base.Dispose(isDisposing);
    }
}
