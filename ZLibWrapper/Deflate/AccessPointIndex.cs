namespace ZLibWrapper.Deflate;

/// <summary>
/// Full flush access points in increasing order. Entry 0 is always
/// <see cref="Start"/>, so a lookup always has a point to return.
/// </summary>
public sealed class AccessPointIndex
{
    /// <summary>
    /// Placeholder for the start of the file. It is not a full flush point: a
    /// reader decodes from it as gzip, with the header, not as raw deflate.
    /// </summary>
    public static readonly AccessPointOffset Start = default;

    private static readonly Comparer<AccessPointOffset> ByUncompressedOffset =
        Comparer<AccessPointOffset>.Create(
            (left, right) => left.OffsetInUncompressedStream.CompareTo(
                right.OffsetInUncompressedStream));

    private readonly List<AccessPointOffset> _points = [Start];

    /// <summary>The number of points, including <see cref="Start"/>.</summary>
    public int Count => _points.Count;

    public AccessPointOffset this[int index] => _points[index];

    /// <summary>
    /// Appends a point after the last one. Both offsets must be greater than
    /// the last point's.
    /// </summary>
    public void Add(AccessPointOffset point)
    {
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
    /// The latest point at or before <paramref name="uncompressedOffset"/>, or
    /// <see cref="Start"/> when no added point is that early.
    /// </summary>
    public AccessPointOffset FindAtOrBefore(long uncompressedOffset)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(uncompressedOffset);

        var position = _points.BinarySearch(
            new AccessPointOffset(uncompressedOffset, 0),
            ByUncompressedOffset);
        // A miss returns the complement of the first later point. Start is at
        // offset 0, so the point before that always exists.
        return _points[position >= 0 ? position : ~position - 1];
    }
}
