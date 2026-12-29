namespace ZLibWrapper.Deflate;

/// <summary>
/// Where to seek to start decompressing at an access point made by a full
/// flush. Both offsets are measured from the start of their stream.
/// </summary>
/// <param name="OffsetInUncompressedStream">
/// Uncompressed bytes before the access point.
/// </param>
/// <param name="OffsetInCompressedStream">
/// Compressed bytes before the access point, where decompression can restart
/// with an empty window.
/// </param>
public readonly record struct AccessPointOffset(
    long OffsetInUncompressedStream,
    long OffsetInCompressedStream);
