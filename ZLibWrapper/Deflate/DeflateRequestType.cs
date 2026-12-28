namespace ZLibWrapper.Deflate;

public enum DeflateRequestType : byte
{
    Uninitialized,

    Write,

    FullFlush,

    Close
}
