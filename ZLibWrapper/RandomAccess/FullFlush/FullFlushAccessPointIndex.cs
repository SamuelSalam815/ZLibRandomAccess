using System.Collections;

namespace ZLibWrapper.RandomAccess.FullFlush;

/// <summary>
/// Access points in increasing order. The first is immediately after the gzip
/// header, so a reader can decode from every point as raw deflate. Only
/// <see cref="Builder"/> can create an index, so every index is valid.
/// </summary>
public sealed class FullFlushAccessPointIndex : IReadOnlyList<AccessPointOffset>, IAccessPointIndex
{
    private static readonly Comparer<AccessPointOffset> ByUncompressedOffset =
        Comparer<AccessPointOffset>.Create(
            (left, right) => left.OffsetInUncompressedStream.CompareTo(
                right.OffsetInUncompressedStream));

    private readonly AccessPointOffset[] _points;

    private FullFlushAccessPointIndex(AccessPointOffset[] points, long uncompressedLength)
    {
        _points = points;
        UncompressedLength = uncompressedLength;
    }

    public int Count => _points.Length;

    public AccessPointOffset this[int index] => _points[index];

    public IEnumerator<AccessPointOffset> GetEnumerator() =>
        _points.AsEnumerable().GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    /// <summary>Length of all the uncompressed data.</summary>
    public long UncompressedLength { get; }

    /// <summary>
    /// The latest point at or before <paramref name="uncompressedOffset"/>.
    /// </summary>
    public AccessPointOffset FindAtOrBefore(long uncompressedOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(uncompressedOffset);

        var position = Array.BinarySearch(
            _points,
            new AccessPointOffset(uncompressedOffset, 0),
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
        private readonly List<AccessPointOffset> _points = [];

        /// <summary>
        /// Appends a point after the last one. The first point must be at
        /// uncompressed offset 0. Both offsets of a later point must be greater
        /// than the last point's.
        /// </summary>
        public void Add(AccessPointOffset point)
        {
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
        public FullFlushAccessPointIndex Build(long uncompressedLength)
        {
            if (_points.Count == 0)
            {
                throw new InvalidOperationException(
                    "An index must have at least one access point.");
            }

            ArgumentOutOfRangeException.ThrowIfLessThan(
                uncompressedLength,
                _points[^1].OffsetInUncompressedStream);
            return new FullFlushAccessPointIndex(_points.ToArray(), uncompressedLength);
        }
    }
}
