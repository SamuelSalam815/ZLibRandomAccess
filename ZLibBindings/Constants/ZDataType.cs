
namespace ZLibBindings.Constants;

[Flags]
public enum ZDataType : int
{
    Z_BINARY = 0,

    Z_TEXT = 1,

    Z_ASCII = Z_TEXT, /* for compatibility with 1.2.2 and earlier */

    Z_UNKNOWN = 2,

    /// a flag set by calling inflate to indicate that
    /// the final block is being decoded
    Z_IS_FINAL_BLOCK = 64,

    /// a flag set by calling inflate to indicate that
    /// the operation stopped after decoding a full deflate block
    Z_END_OF_BLOCK = 128,

    /// a flag set by calling inflate to indicate that
    /// the operation stopped after processing a deflate block header, but
    /// before decoding any data in that block
    Z_END_OF_HEADER = 256,
}
