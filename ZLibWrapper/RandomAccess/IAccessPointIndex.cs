namespace ZLibWrapper.RandomAccess;

public interface IAccessPointIndex
{
    /// <summary>Length of all the uncompressed data.</summary>
    long UncompressedLength { get; }
}
