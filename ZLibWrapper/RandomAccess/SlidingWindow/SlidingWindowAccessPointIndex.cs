using System.Collections;

namespace ZLibWrapper.RandomAccess.SlidingWindow;

/// <summary>
/// Access points in increasing order. The first is immediately after the gzip
/// header. Each point carries the window that its next block can refer to, so a
/// reader can decode from any point as raw deflate after it loads that window.
/// Only <see cref="Builder"/> can create an index, so every index is valid.
/// </summary>
public sealed class SlidingWindowAccessPointIndex : IReadOnlyList<AccessPointWithWindow>, IAccessPointIndex
{
    private static readonly Comparer<AccessPointWithWindow> ByUncompressedOffset =
        Comparer<AccessPointWithWindow>.Create(
            (left, right) => left.OffsetInUncompressedStream.CompareTo(
                right.OffsetInUncompressedStream));

    private readonly AccessPointWithWindow[] _points;

    private SlidingWindowAccessPointIndex(
        AccessPointWithWindow[] points,
        long uncompressedLength)
    {
        _points = points;
        UncompressedLength = uncompressedLength;
    }

    public int Count => _points.Length;

    public AccessPointWithWindow this[int index] => _points[index];

    public IEnumerator<AccessPointWithWindow> GetEnumerator() =>
        _points.AsEnumerable().GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Length of all the uncompressed data.</summary>
    public long UncompressedLength { get; }

    /// <summary>
    /// The latest point at or before <paramref name="uncompressedOffset"/>.
    /// </summary>
    public AccessPointWithWindow FindAtOrBefore(long uncompressedOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(uncompressedOffset);

        var position = Array.BinarySearch(
            _points,
            new AccessPointWithWindow(uncompressedOffset, 0, [], 0),
            ByUncompressedOffset);
        // A miss returns the complement of the first later point. The first point
        // is at offset 0, so the point before that always exists.
        return _points[position >= 0 ? position : ~position - 1];
    }

    /// <summary>
    /// Collects access points and checks that they make a valid index.
    /// </summary>
    public sealed class Builder
    {
        private readonly List<AccessPointWithWindow> _points = [];

        /// <summary>
        /// Appends a point after the last one. The first point must be at
        /// uncompressed offset 0. Both offsets of a later point must be greater
        /// than the last point's.
        /// </summary>
        public void Add(AccessPointWithWindow point)
        {
            ArgumentNullException.ThrowIfNull(point.Window);
            if (_points.Count == 0)
            {
                ArgumentOutOfRangeException.ThrowIfNotEqual(
                    point.OffsetInUncompressedStream,
                    0);
                ArgumentOutOfRangeException.ThrowIfNegative(
                    point.OffsetInCompressedStream);
            }
            else
            {
                var last = _points[^1];
                ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
                    point.OffsetInUncompressedStream,
                    last.OffsetInUncompressedStream);
                ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
                    point.OffsetInCompressedStream,
                    last.OffsetInCompressedStream);
            }

            _points.Add(point);
        }

        /// <param name="uncompressedLength">
        /// Length of all the uncompressed data. It cannot be before the last point.
        /// </param>
        public SlidingWindowAccessPointIndex Build(long uncompressedLength)
        {
            if (_points.Count == 0)
            {
                throw new InvalidOperationException(
                    "An index must have at least one access point.");
            }

            ArgumentOutOfRangeException.ThrowIfLessThan(
                uncompressedLength,
                _points[^1].OffsetInUncompressedStream);
            return new SlidingWindowAccessPointIndex(_points.ToArray(), uncompressedLength);
        }
    }
}
