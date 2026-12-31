using ZLibBindings;
using ZLibBindings.Constants;
using ZLibWrapper.Deflate;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Inflate;

/// <summary>
/// Reads compressed data from an input stream and decompresses it with zlib.
/// </summary>
internal sealed unsafe class Inflater : IDisposable
{
    private readonly ZStreamHandle _zlibState = new();

    private readonly byte[] _inputBuffer = new byte[1024];

    private readonly Stream _inputStream;

    private int _inputBytesConsumed;

    private int _inputBytesAvailable;

    private bool _isFinished;

    /// <param name="inputStream">
    /// Stays open when this is disposed. The caller must close it.
    /// </param>
    public Inflater(Stream inputStream, ZWindowBits windowBits)
    {
        _inputStream = inputStream;
        ZLibLowLevelBindings.inflateInit2(_zlibState.Stream, windowBits)
            .AssertIsOk();
    }

    public int DeflateBlockBoundaryCount { get; private set; }

    public bool IsDisposed => _zlibState.IsClosed;

    /// <summary>
    /// Moves the input stream to <paramref name="point"/> and decompresses from
    /// there as raw deflate.
    /// </summary>
    public void StartAt(AccessPointOffset point)
    {
        // The gzip header does not contain the window size. The largest window
        // can decompress data that was made with any smaller one.
        ZLibLowLevelBindings.inflateReset2(
                _zlibState.Stream,
                ZWindowBits.RawDeflateStreamWindowSize32Kb)
            .AssertIsOk();
        _inputBytesConsumed = 0;
        _inputBytesAvailable = 0;
        _isFinished = false;
        _inputStream.Position = point.OffsetInCompressedStream;
    }

    /// <returns>
    /// The number of bytes written to <paramref name="buffer"/>, or 0 at the end
    /// of the compressed data.
    /// </returns>
    public int Read(Span<byte> buffer)
    {
        if (buffer.IsEmpty || _isFinished)
        {
            return 0;
        }

        InflateResult result;
        do
        {
            var input = GetUnconsumedInput();
            result = InflateIntoOutputBuffer(input, buffer);
            RecordProgress(result);
        } while (result.BytesProduced == 0 && !_isFinished);

        return result.BytesProduced;
    }

    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        try
        {
            ZLibLowLevelBindings.inflateEnd(_zlibState.Stream).AssertIsOk();
        }
        finally
        {
            _zlibState.Dispose();
        }
    }

    /// <returns>
    /// The next compressed bytes, or an empty span if the input stream has ended.
    /// </returns>
    private ReadOnlySpan<byte> GetUnconsumedInput()
    {
        if (_inputBytesAvailable == 0)
        {
            _inputBytesConsumed = 0;
            _inputBytesAvailable =
                _inputStream.Read(_inputBuffer, 0, _inputBuffer.Length);
        }

        return _inputBuffer.AsSpan(_inputBytesConsumed, _inputBytesAvailable);
    }

    /// <summary>
    /// Calls inflate once. It can fill <paramref name="outputBuffer"/> before it
    /// has consumed all of <paramref name="input"/>.
    /// </summary>
    private InflateResult InflateIntoOutputBuffer(
        ReadOnlySpan<byte> input,
        Span<byte> outputBuffer)
    {
        fixed (byte* inputPtr = input)
        fixed (byte* outputPtr = outputBuffer)
        {
            _zlibState.SetInputBuffer(inputPtr, input.Length);
            _zlibState.SetOutputBuffer(outputPtr, outputBuffer.Length);
            // Z_BLOCK stops at each block boundary, so that they can be counted.
            var returnCode = ZLibLowLevelBindings
                .inflate(_zlibState.Stream, ZFlushValue.Z_BLOCK)
                .GuardAgainstFatalErrors(_zlibState.Stream);
            AssertIsOkOrStreamEnd(returnCode, inputEnded: input.IsEmpty);

            return new InflateResult(
                returnCode,
                BytesConsumed: input.Length - _zlibState.UnusedInputBytes,
                BytesProduced: outputBuffer.Length - _zlibState.UnusedOutputBytes,
                IsAtBlockBoundary: _zlibState.Stream->_zDataType.HasFlag(
                    ZDataType.Z_END_OF_BLOCK));
        }
    }

    private void RecordProgress(InflateResult result)
    {
        _inputBytesConsumed += result.BytesConsumed;
        _inputBytesAvailable -= result.BytesConsumed;
        _isFinished = result.ReturnCode is NonFatalReturnCode.Z_STREAM_END;
        if (result.IsAtBlockBoundary)
        {
            DeflateBlockBoundaryCount++;
        }
    }

    private static void AssertIsOkOrStreamEnd(
        NonFatalReturnCode returnCode,
        bool inputEnded)
    {
        if (inputEnded &&
            returnCode is not (NonFatalReturnCode.Z_OK or NonFatalReturnCode.Z_STREAM_END))
        {
            throw new InvalidDataException(
                $"The input ended before the compressed data was complete, so it is probably truncated. zlib returned {returnCode}.");
        }

        returnCode.AssertIsOneOf(
            NonFatalReturnCode.Z_OK,
            NonFatalReturnCode.Z_STREAM_END);
    }

    private readonly record struct InflateResult(
        NonFatalReturnCode ReturnCode,
        int BytesConsumed,
        int BytesProduced,
        bool IsAtBlockBoundary);
}
