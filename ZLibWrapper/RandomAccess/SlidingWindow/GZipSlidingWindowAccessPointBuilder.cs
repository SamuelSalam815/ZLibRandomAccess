using ZLibBindings.Constants;
using ZLibWrapper.Inflate;

namespace ZLibWrapper.RandomAccess.SlidingWindow;

/// <summary>
/// Decompresses a whole gzip stream once and records an access point at the
/// first deflate block boundary after each interval of uncompressed bytes.
/// </summary>
public class GZipSlidingWindowAccessPointBuilder
{
    private readonly Stream _inputStream;
    private readonly long _accessPointInterval;

    /// <param name="accessPointInterval">
    /// Minimum uncompressed bytes between access points. A point can only be at a
    /// block boundary, so the real gap can be larger.
    /// </param>
    /// <param name="inputStream">
    /// A readable stream with the gzip data at its current position. It stays
    /// open.
    /// </param>
    public GZipSlidingWindowAccessPointBuilder(long accessPointInterval, Stream inputStream)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(accessPointInterval);
        ArgumentNullException.ThrowIfNull(inputStream);
        _accessPointInterval = accessPointInterval;
        _inputStream = inputStream;
    }

    /// <exception cref="InvalidDataException">
    /// The gzip data ended before its final block. The inflater throws it.
    /// </exception>
    public SlidingWindowAccessPointIndex Build()
    {
        using var inflater = new Inflater(
            _inputStream,
            ZWindowBits.GZipStream | ZWindowBits.WindowSize32Kb);
        var index = new SlidingWindowAccessPointIndex.Builder();
        var lastPointOffset = -_accessPointInterval;

        while (true)
        {
            // It returns false only after the final block, which this loop never
            // passes. Truncated input makes the inflater throw.
            inflater.TryInflateToNextBlockBoundary();

            // At the final block boundary no data follows, so a point there is useless.
            if (inflater.IsInFinalBlock)
            {
                return index.Build(inflater.UncompressedBytesProduced);
            }

            if (inflater.UncompressedBytesProduced - lastPointOffset >= _accessPointInterval)
            {
                index.Add(
                    new AccessPointWithWindow(
                        inflater.UncompressedBytesProduced,
                        inflater.CompressedBytesConsumed,
                        inflater.CopyWindow(),
                        (byte)inflater.UnusedBitCount));
                lastPointOffset = inflater.UncompressedBytesProduced;
            }
        }
    }
}
