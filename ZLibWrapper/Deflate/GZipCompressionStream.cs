using ZLibBindings;
using ZLibBindings.Constants;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

public unsafe class GZipCompressionStream : StreamWithLeaveOpenFlag
{
    private const int DefaultOutputBufferSize = 1024;

    // zlib restarts a flush marker that fills the output buffer. A marker is five
    // bytes, so a five byte buffer would make it restart forever. zlib.h asks for
    // more than six.
    private const int MinimumOutputBufferSize = 7;

    private readonly ZStreamHandle _zlibState = new();

    private readonly byte[] _outputBuffer;

    private readonly Stream _outputStream;

    private readonly int? _accessPointByteInterval;

    private long _uncompressedBytesWritten;

    private long _compressedBytesWritten;

    private bool _hasLostOutput;

    /// <summary>
    /// Raised after each full flush, once the compressed bytes up to the access
    /// point have been written to the output stream.
    /// </summary>
    public event EventHandler<AccessPointOffset>? AccessPointCreated;

    /// <param name="accessPointByteInterval">
    /// Uncompressed bytes between full flush access points, or
    /// <see langword="null"/> to never full flush.
    /// </param>
    /// <param name="outputBufferSize">
    /// Size in bytes of the buffer for compressed data, at least 7. An access
    /// point can have a repeated flush marker, which wastes a few bytes, if the
    /// compressed data between access points does not fit in the buffer.
    /// </param>
    public GZipCompressionStream(
        Stream outputStream,
        bool leaveOpen = false,
        int? accessPointByteInterval = null,
        int outputBufferSize = DefaultOutputBufferSize) :
        base(leaveOpen)
    {
        if (accessPointByteInterval is { } interval)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(interval);
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(
            outputBufferSize,
            MinimumOutputBufferSize);

        _outputStream = outputStream;
        _outputBuffer = new byte[outputBufferSize];
        _accessPointByteInterval = accessPointByteInterval;
        ZLibLowLevelBindings.deflateInit2(
                _zlibState.Stream,
                ZCompressionLevel.Z_DEFAULT_COMPRESSION,
                ZDeflateCompressionMethod.Z_DEFLATED,
                ZWindowBits.WindowSize32Kb | ZWindowBits.GZipStream)
            .AssertIsOk();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ObjectDisposedException.ThrowIf(_zlibState.IsClosed, this);
        ThrowIfOutputWasLost();
        var remaining = buffer.AsSpan(offset, count);
        while (!remaining.IsEmpty)
        {
            var (bytesToWrite, endsAtAccessPoint) = GetNextSegment(
                remaining.Length,
                _uncompressedBytesWritten,
                _accessPointByteInterval);
            var flushValue = endsAtAccessPoint
                ? ZFlushValue.Z_FULL_FLUSH
                : ZFlushValue.Z_NO_FLUSH;

            Compress(remaining.Slice(0, bytesToWrite), flushValue);
            _uncompressedBytesWritten += bytesToWrite;
            remaining = remaining.Slice(bytesToWrite);

            if (endsAtAccessPoint)
            {
                OnAccessPointCreated();
            }
        }
    }

    private static (int BytesToWrite, bool EndsAtAccessPoint) GetNextSegment(
        int bytesRemaining,
        long uncompressedBytesWritten,
        int? accessPointByteInterval)
    {
        if (accessPointByteInterval is not { } interval)
        {
            return (bytesRemaining, false);
        }

        var bytesUntilAccessPoint = (int)(interval - uncompressedBytesWritten % interval);
        return bytesRemaining >= bytesUntilAccessPoint
            ? (bytesUntilAccessPoint, true)
            : (bytesRemaining, false);
    }

    private void OnAccessPointCreated()
    {
        AccessPointCreated?.Invoke(
            this,
            new AccessPointOffset(
                _uncompressedBytesWritten,
                _compressedBytesWritten));
    }

    private void Compress(ReadOnlySpan<byte> input, ZFlushValue flushValue)
    {
        DeflateResult result;
        do
        {
            result = DeflateOnce(input, flushValue);
            result.ReturnCode.AssertIs(NonFatalReturnCode.Z_OK);
            input = input.Slice(result.BytesConsumed);
        } while (result.IsOutputBufferFull);
    }

    /// <summary>
    /// Calls deflate with an empty output buffer and writes what it produced to
    /// the output stream. It can fill the output buffer before it has consumed
    /// all of <paramref name="input"/>.
    /// </summary>
    private DeflateResult DeflateOnce(
        ReadOnlySpan<byte> input,
        ZFlushValue flushValue)
    {
        // An event handler can dispose this stream during a write.
        ObjectDisposedException.ThrowIf(_zlibState.IsClosed, this);
        fixed (byte* inputPtr = input)
        fixed (byte* outputPtr = _outputBuffer)
        {
            _zlibState.SetInputBuffer(inputPtr, input.Length);
            _zlibState.SetOutputBuffer(outputPtr, _outputBuffer.Length);
            var returnCode = ZLibLowLevelBindings
                .deflate(_zlibState.Stream, flushValue)
                .GuardAgainstFatalErrors(_zlibState.Stream);

            var bytesConsumed =
                input.Length - checked((int)_zlibState.Stream->avail_in);

            var bytesProduced =
                _outputBuffer.Length - checked((int)_zlibState.Stream->avail_out);
            WriteOutput(bytesProduced);
            return new DeflateResult(
                returnCode,
                bytesConsumed,
                IsOutputBufferFull: _zlibState.Stream->avail_out == 0);
        }
    }

    private void WriteOutput(int byteCount)
    {
        try
        {
            _outputStream.Write(_outputBuffer, 0, byteCount);
        }
        catch
        {
            // zlib cannot produce these bytes again.
            _hasLostOutput = true;
            throw;
        }

        _compressedBytesWritten += byteCount;
    }

    private readonly record struct DeflateResult(
        NonFatalReturnCode ReturnCode,
        int BytesConsumed,
        bool IsOutputBufferFull);

    private void ThrowIfOutputWasLost()
    {
        if (_hasLostOutput)
        {
            throw new InvalidOperationException(
                "An earlier write to the output stream failed, so the compressed data is incomplete.");
        }
    }

    public override void Flush()
    {
        ObjectDisposedException.ThrowIf(_zlibState.IsClosed, this);
        ThrowIfOutputWasLost();
        // Input that zlib still holds stays there: a zlib flush would reduce
        // compression and make the output depend on when callers flush.
        _outputStream.Flush();
    }

    protected override void Dispose(bool isDisposing)
    {
        try
        {
            if (!_zlibState.IsClosed)
            {
                FinishAndReleaseStream();
            }
        }
        finally
        {
            base.Dispose(isDisposing);
        }
    }

    private void FinishAndReleaseStream()
    {
        try
        {
            // A gzip trailer would make incomplete data look complete.
            if (!_hasLostOutput)
            {
                Finish();
            }
        }
        finally
        {
            ZLibLowLevelBindings.deflateEnd(_zlibState.Stream);
            _zlibState.Dispose();
        }
    }

    private void Finish()
    {
        NonFatalReturnCode returnCode;
        do
        {
            returnCode = DeflateOnce([], ZFlushValue.Z_FINISH).ReturnCode;
        } while (returnCode is NonFatalReturnCode.Z_OK);

        returnCode.AssertIs(NonFatalReturnCode.Z_STREAM_END);
    }

    protected override void OnDisposeAndNotLeavingOpen()
    {
        _outputStream.Dispose();
    }

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => !_zlibState.IsClosed;
    public override long Length => _outputStream.Length;

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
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
}
