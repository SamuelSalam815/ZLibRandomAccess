namespace ZLibWrapper.zran;

public record StateSnapshot(
    long OffsetInUncompressedStream,
    long OffsetInCompressedStream,
    byte[] DecompressorState);
