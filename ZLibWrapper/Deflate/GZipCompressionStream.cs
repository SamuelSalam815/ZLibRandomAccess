using System.Diagnostics;
using System.IO.Hashing;
using System.Runtime.InteropServices;
using ZLibBindings;
using ZLibBindings.Constants;
using ZLibBindings.State;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

public unsafe class GZipCompressionStream : StreamWithLeaveOpenFlag
{
    private DeflateLogic _logic;

    private DeflateCallResult? _lastDeflateCallResult = null;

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
    }

    public override void Flush()
    {
        checked
        {
            var numberOfBytesToWrite = OutputBufferSize - _stream.Stream->avail_out;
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
            WriteFromInputPointer(bufferPtr + offset, count);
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
                        AssertCrcMatches();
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
                        _stream.Stream,
                        flushValue.Value)
                    .GuardAgainstFatalErrors(_stream.Stream);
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

    private void AssertCrcMatches()
    {
        var zlibCrc = _stream.Stream->adler;
        var currentCrc = _crc.GetCurrentHashAsUInt32();
        if (zlibCrc != currentCrc)
        {
            throw new Exception();
        }
    }

    private void ExecuteInitialize(byte* inputBuffer, int bufferLength)
    {
        checked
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

            _stream.SetInputBuffer(inputBuffer, bufferLength);
            _stream.SetOutputBuffer(_outputBuffer, OutputBufferSize);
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
        if (!_stream.IsClosed)
        {
            FinishStream();
            _stream.Dispose();
            NativeMemory.Free(_outputBuffer);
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
                        _stream.Stream,
                        flushValue.Value)
                    .GuardAgainstFatalErrors(_stream.Stream);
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
