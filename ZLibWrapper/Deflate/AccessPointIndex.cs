namespace ZLibWrapper.Deflate;

/// <summary>
/// Access points in increasing order. The first is immediately after the gzip
/// header, so a reader can decode from every point as raw deflate.
/// </summary>
public sealed class AccessPointIndex
{
    private static readonly Comparer<AccessPointOffset> ByUncompressedOffset =
        Comparer<AccessPointOffset>.Create(
            (left, right) => left.OffsetInUncompressedStream.CompareTo(
                right.OffsetInUncompressedStream));

    private readonly List<AccessPointOffset> _points = [];

    public int Count => _points.Count;

    public AccessPointOffset this[int index] => _points[index];

    /// <summary>
    /// Appends a point after the last one. The first point must be at uncompressed
    /// offset 0. Both offsets of a later point must be greater than the last
    /// point's.
    /// </summary>
    public void Add(AccessPointOffset point)
    {
        if (_points.Count == 0)
        {
            ArgumentOutOfRangeException.ThrowIfNotEqual(
                point.OffsetInUncompressedStream,
                0);
            _points.Add(point);
            return;
        }

        var last = _points[^1];
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            point.OffsetInUncompressedStream,
            last.OffsetInUncompressedStream);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(
            point.OffsetInCompressedStream,
            last.OffsetInCompressedStream);
        _points.Add(point);
    }

    /// <summary>
    /// The latest point at or before <paramref name="uncompressedOffset"/>.
    /// </summary>
    public AccessPointOffset FindAtOrBefore(long uncompressedOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(uncompressedOffset);
        if (_points.Count == 0)
        {
            throw new InvalidOperationException("The index has no access points.");
        }

        var position = _points.BinarySearch(
            new AccessPointOffset(uncompressedOffset, 0),
            ByUncompressedOffset);
        // A miss returns the complement of the first later point. The first point
        // is at offset 0, so the point before that always exists.
        return _points[position >= 0 ? position : ~position - 1];
    }
}
