using ZLibBindings;
using ZLibBindings.Constants;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

/// <summary>
/// Compresses input with zlib and writes the gzip data to an output stream.
/// </summary>
internal sealed unsafe class GZipDeflater : IDisposable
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
    public GZipDeflater(Stream outputStream, int outputBufferSize)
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

    /// <summary>
    /// Writes the gzip header without compressing anything. Call it once, before
    /// <see cref="Compress"/>.
    /// </summary>
    public void WriteHeader()
    {
        // The header length varies, so a full output buffer does not show if the
        // header is complete. Only Z_BUF_ERROR shows that zlib has no more output.
        var result = DeflateIntoOutputBuffer([], ZFlushValue.Z_NO_FLUSH);
        while (result.ReturnCode is NonFatalReturnCode.Z_OK)
        {
            WriteOutputBufferToStream(result);
            result = DeflateIntoOutputBuffer([], ZFlushValue.Z_NO_FLUSH);
        }

        result.ReturnCode.AssertIs(NonFatalReturnCode.Z_BUF_ERROR);
    }

    public void Compress(ReadOnlySpan<byte> input, ZFlushValue flushValue)
    {
        DeflateResult result;
        do
        {
            result = DeflateIntoOutputBuffer(input, flushValue);
            result.ReturnCode.AssertIs(NonFatalReturnCode.Z_OK);
            WriteOutputBufferToStream(result);
            input = input[result.BytesConsumed..];
        } while (result.MayHaveMoreOutput);
    }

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
                WriteRemainingDataAndTrailer();
            }
        }
        finally
        {
            ZLibLowLevelBindings.deflateEnd(_zlibState.Stream);
            _zlibState.Dispose();
        }
    }

    private void WriteRemainingDataAndTrailer()
    {
        DeflateResult result;
        do
        {
            result = DeflateIntoOutputBuffer([], ZFlushValue.Z_FINISH);
            result.ReturnCode.AssertIsOneOf(
                NonFatalReturnCode.Z_OK,
                NonFatalReturnCode.Z_STREAM_END);
            WriteOutputBufferToStream(result);
        } while (result.ReturnCode is NonFatalReturnCode.Z_OK);

        result.ReturnCode.AssertIs(NonFatalReturnCode.Z_STREAM_END);
    }

    /// <summary>
    /// Calls deflate once and overwrites the output buffer. It can fill the output
    /// buffer before it has consumed all of <paramref name="input"/>.
    /// </summary>
    private DeflateResult DeflateIntoOutputBuffer(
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

            return new DeflateResult(
                returnCode,
                BytesConsumed: input.Length - _zlibState.UnusedInputBytes,
                BytesProduced: _outputBuffer.Length - _zlibState.UnusedOutputBytes,
                MayHaveMoreOutput: _zlibState.UnusedOutputBytes == 0);
        }
    }

    private void WriteOutputBufferToStream(DeflateResult result)
    {
        try
        {
            _outputStream.Write(_outputBuffer, 0, result.BytesProduced);
        }
        catch
        {
            // zlib cannot produce these bytes again.
            _hasOutputFailed = true;
            throw;
        }

        UncompressedBytesWritten += result.BytesConsumed;
        CompressedBytesWritten += result.BytesProduced;
    }

    private readonly record struct DeflateResult(
        NonFatalReturnCode ReturnCode,
        int BytesConsumed,
        int BytesProduced,
        bool MayHaveMoreOutput);
}
