namespace ZLibWrapper.RandomAccess.SlidingWindow;

public readonly record struct AccessPointWithWindow(
    long OffsetInUncompressedStream,
    long OffsetInCompressedStream,
    byte[] Window,
    int PreviousBlockBitsUsed
    );
