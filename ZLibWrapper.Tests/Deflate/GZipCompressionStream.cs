using System;
using System.Diagnostics;
using System.IO;
using System.Reflection.Metadata;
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

        // Zero-out the newly allocated memory
        *_stream = new z_stream_s();
        _outputBuffer = (byte*)Marshal.AllocHGlobal(OutputBufferSize);
        for (var i = 0; i < outputStream.Length; i++)
        {
            _outputBuffer[i] = 0;
        }
    }

    public override void Flush()
    {
        checked
        {
            var numberOfBytesToWrite = OutputBufferSize - _stream->avail_out;
            _outputStream.Write(
                new Span<byte>(_outputBuffer, (int)numberOfBytesToWrite));
            _stream->next_out = _outputBuffer;
            _stream->avail_out = OutputBufferSize;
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
        fixed (byte* bufferPtr = buffer)
        {
            WriteFromInputPointer(bufferPtr, count);
        }
    }

    private void WriteFromInputPointer(byte* inputBuffer, int bufferLength)
    {
        var breakLoopGracefully = false;
        int iterations;
        for (iterations = 0;
             iterations < 10_000 && !breakLoopGracefully;
             iterations++)
        {
            var result = _logic.Decide(
                _lastDeflateCallResult,
                StreamView,
                false);
            _logic = result.NewLogic;

            if (result.Action.TryGetBookKeeping(out var bookKeeping))
            {
                switch (bookKeeping)
                {
                    case BookKeepingAction.Initialize:
                        ExecuteInitialize(inputBuffer, bufferLength);
                        continue;
                    case BookKeepingAction.MakeRoomInInputBuffer:
                        // we're only provided one input buffer, and have
                        // already read it, so we can only stop.
                        breakLoopGracefully = true;
                        continue;
                    case BookKeepingAction.MakeRoomInOutputBuffer:
                        Flush();
                        break;
                    default:
                        throw new Exception(
                            $"Encountered unhandled book keeping action '{bookKeeping}'.");
                }
            }
            else if (result.Action.TryGetDeflate(out var flushValue))
            {
                var returnCode = ZLibLowLevelBindings.deflate(
                        _stream,
                        flushValue.Value)
                    .GuardAgainstFatalErrors(_stream);
                _lastDeflateCallResult = new DeflateCallResult(
                    flushValue.Value,
                    returnCode);
            }
            else
            {
                throw new UnreachableException(
                    "This should never be reached when all types of actions are handled exhaustively.");
            }
        }

        if (!breakLoopGracefully)
        {
            throw new UnreachableException(
                $"Failed to terminate loop gracefully after {iterations} iterations, this may indicate an infinite loop.");
        }
    }

    private void ExecuteInitialize(byte* inputBuffer, int bufferLength)
    {
        checked
        {
            _stream->zalloc = null;
            _stream->zfree = null;
            _stream->opaque = null;
            var returnCode = ZLibLowLevelBindings.deflateInit2(
                    _stream,
                    ZCompressionLevel.Z_DEFAULT_COMPRESSION,
                    ZDeflateCompressionMethod.Z_DEFLATED,
                    ZWindowBits.WindowSize32Kb | ZWindowBits.GZipStream)
                .GuardAgainstFatalErrors(_stream);

            if (returnCode is not NonFatalReturnCode.Z_OK)
            {
                // todo: use a more speific exception type
                throw new Exception(
                    $"Expected return code '{NonFatalReturnCode.Z_OK}' after initialization but got '{returnCode}' instead!");
            }

            _stream->next_in = inputBuffer;
            _stream->avail_in = (uint)bufferLength;
            _stream->next_out = _outputBuffer;
            _stream->avail_out = (uint)OutputBufferSize;
        }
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
            FinishStream();
            Marshal.FreeHGlobal((nint)_stream);
            Marshal.FreeHGlobal((nint)_outputBuffer);
            _stream = null;
        }

        base.Dispose(isDisposing);
    }

    private void FinishStream()
    {
        var breakLoopGracefully = false;
        int iterations;
        for (iterations = 0;
             iterations < 10_000 && !breakLoopGracefully;
             iterations++)
        {
            var result = _logic.Decide(
                _lastDeflateCallResult,
                StreamView,
                true);
            _logic = result.NewLogic;

            if (result.Action.TryGetBookKeeping(out var bookKeeping))
            {
                switch (bookKeeping)
                {
                    case BookKeepingAction.Initialize:
                        ExecuteInitialize(null, 0);
                        continue;
                    case BookKeepingAction.MakeRoomInInputBuffer:
                        // todo error message, this should be impossible
                        throw new Exception();
                    case BookKeepingAction.MakeRoomInOutputBuffer:
                        Flush();
                        break;
                    case BookKeepingAction.Complete:
                        Flush();
                        breakLoopGracefully = true;
                        continue;
                    default:
                        throw new Exception(
                            $"Encountered unhandled book keeping action '{bookKeeping}'.");
                }
            }
            else if (result.Action.TryGetDeflate(out var flushValue))
            {
                var returnCode = ZLibLowLevelBindings.deflate(
                        _stream,
                        flushValue.Value)
                    .GuardAgainstFatalErrors(_stream);
                _lastDeflateCallResult = new DeflateCallResult(
                    flushValue.Value,
                    returnCode);
            }
            else
            {
                throw new UnreachableException(
                    "This should never be reached when all types of actions are handled exhaustively.");
            }
        }

        if (!breakLoopGracefully)
        {
            throw new UnreachableException(
                $"Failed to terminate loop gracefully after {iterations} iterations, this may indicate an infinite loop.");
        }
    }
}
