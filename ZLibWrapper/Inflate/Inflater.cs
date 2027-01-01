using ZLibBindings;
using ZLibBindings.Constants;
using ZLibWrapper.Deflate;
using ZLibWrapper.Extensions;
using ZLibWrapper.RandomAccess;
using ZLibWrapper.RandomAccess.FullFlush;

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

    public long UncompressedBytesProduced { get; private set; }

    /// <summary>
    /// Includes the last byte when only some of its bits are used. See
    /// <see cref="UnusedBitCount"/>.
    /// </summary>
    public long CompressedBytesConsumed { get; private set; }

    /// <summary>
    /// At a block boundary, the number of bits (0 to 7) in the last consumed byte
    /// that belong to the next block.
    /// </summary>
    public int UnusedBitCount => _zlibState.Stream->_zDataType.GetUnusedBitCount();

    /// <summary>
    /// At a block boundary, true if there are no more blocks.
    /// </summary>
    public bool IsInFinalBlock =>
        _zlibState.Stream->_zDataType.HasFlag(ZDataType.Z_IS_FINAL_BLOCK);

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
        UncompressedBytesProduced = point.OffsetInUncompressedStream;
        CompressedBytesConsumed = point.OffsetInCompressedStream;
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
            result = InflateNextInput(buffer);
        } while (result.BytesProduced == 0 && !_isFinished);

        return result.BytesProduced;
    }

    /// <summary>
    /// Decompresses to the end of the header or of the next block, and discards
    /// the output.
    /// </summary>
    /// <returns>
    /// <see langword="false"/> if the stream ended, which is after the call that
    /// follows the final block boundary and consumes the gzip trailer. Input that
    /// ends early throws <see cref="InvalidDataException"/> instead.
    /// </returns>
    public bool TryInflateToNextBlockBoundary()
    {
        Span<byte> discardedOutput = stackalloc byte[4096];
        while (!_isFinished)
        {
            var result = InflateNextInput(discardedOutput);
            if (result.IsAtBlockBoundary)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Copies the most recent output, at most 32 KB, that the next block can refer
    /// to.
    /// </summary>
    public byte[] CopyWindow()
    {
        uint length;
        ZLibLowLevelBindings
            .inflateGetDictionary(_zlibState.Stream, null, &length)
            .AssertIsOk();
        var window = new byte[length];
        fixed (byte* windowPtr = window)
        {
            ZLibLowLevelBindings
                .inflateGetDictionary(_zlibState.Stream, windowPtr, &length)
                .AssertIsOk();
        }

        return window;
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

    private InflateResult InflateNextInput(Span<byte> outputBuffer)
    {
        var input = GetUnconsumedInput();
        var result = InflateIntoOutputBuffer(input, outputBuffer);
        RecordProgress(result);
        return result;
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
        CompressedBytesConsumed += result.BytesConsumed;
        UncompressedBytesProduced += result.BytesProduced;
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
