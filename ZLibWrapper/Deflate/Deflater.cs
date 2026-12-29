using ZLibBindings;
using ZLibBindings.Constants;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

/// <summary>
/// Compresses input with zlib and writes the gzip data to an output stream.
/// </summary>
internal sealed unsafe class Deflater : IDisposable
{
    // zlib restarts a flush marker that fills the output buffer. A marker is five
    // bytes, so a five byte buffer would make it restart forever. zlib.h asks for
    // more than six.
    private const int MinimumOutputBufferSize = 7;

    private readonly ZStreamHandle _zlibState = new();

    private readonly byte[] _outputBuffer;

    private readonly Stream _outputStream;

    private bool _hasOutputFailed;

    /// <param name="outputStream">
    /// Stays open when this is disposed. The caller must close it.
    /// </param>
    public Deflater(Stream outputStream, int outputBufferSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(
            outputBufferSize,
            MinimumOutputBufferSize);

        _outputStream = outputStream;
        _outputBuffer = new byte[outputBufferSize];
        ZLibLowLevelBindings.deflateInit2(
                _zlibState.Stream,
                ZCompressionLevel.Z_DEFAULT_COMPRESSION,
                ZDeflateCompressionMethod.Z_DEFLATED,
                ZWindowBits.WindowSize32Kb | ZWindowBits.GZipStream)
            .AssertIsOk();
    }

    public long UncompressedBytesWritten { get; private set; }

    public long CompressedBytesWritten { get; private set; }

    public bool IsDisposed => _zlibState.IsClosed;

    public void Compress(ReadOnlySpan<byte> input, ZFlushValue flushValue)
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
        // An access point event handler can dispose the stream during a write.
        ObjectDisposedException.ThrowIf(_zlibState.IsClosed, this);
        fixed (byte* inputPtr = input)
        fixed (byte* outputPtr = _outputBuffer)
        {
            _zlibState.SetInputBuffer(inputPtr, input.Length);
            _zlibState.SetOutputBuffer(outputPtr, _outputBuffer.Length);
            var returnCode = ZLibLowLevelBindings
                .deflate(_zlibState.Stream, flushValue)
                .GuardAgainstFatalErrors(_zlibState.Stream);

            var bytesConsumed = input.Length - _zlibState.UnusedInputBytes;
            UncompressedBytesWritten += bytesConsumed;

            var bytesProduced = _outputBuffer.Length - _zlibState.UnusedOutputBytes;
            WriteOutput(bytesProduced);
            return new DeflateResult(
                returnCode,
                bytesConsumed,
                IsOutputBufferFull: _zlibState.UnusedOutputBytes == 0);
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
            _hasOutputFailed = true;
            throw;
        }

        CompressedBytesWritten += byteCount;
    }

    private readonly record struct DeflateResult(
        NonFatalReturnCode ReturnCode,
        int BytesConsumed,
        bool IsOutputBufferFull);

    public void ThrowIfOutputFailed()
    {
        if (_hasOutputFailed)
        {
            throw new InvalidOperationException(
                "An earlier write to the output stream failed, so the compressed data is incomplete.");
        }
    }

    /// <summary>
    /// Writes the remaining compressed data and the gzip trailer, then releases
    /// the zlib state.
    /// </summary>
    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        try
        {
            // A gzip trailer would make incomplete data look complete.
            if (!_hasOutputFailed)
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
}
