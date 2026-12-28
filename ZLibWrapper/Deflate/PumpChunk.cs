namespace ZLibWrapper.Deflate;

/// <summary>
/// The next piece of a write to pump, as decided by
/// <see cref="FullFlushAccessPointSpacer.DecideDecideNextChunk"/>.
/// </summary>
/// <param name="ByteCount">How many bytes to pump.</param>
/// <param name="RequestType">
/// <see cref="DeflateRequestType.FullFlush"/> when the chunk ends at an access
/// point, otherwise <see cref="DeflateRequestType.Write"/>.
/// </param>
/// <param name="BytesReadSinceAccessPoint">
/// The caller stores this and passes it to the next
/// <see cref="FullFlushAccessPointSpacer.DecideDecideNextChunk"/> call.
/// </param>
public readonly record struct PumpChunk(
    int ByteCount,
    DeflateRequestType RequestType,
    int BytesReadSinceAccessPoint);
