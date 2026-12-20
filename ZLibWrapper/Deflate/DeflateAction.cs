using System.Diagnostics.CodeAnalysis;
using ZLibBindings.Constants;

namespace ZLibWrapper.Deflate;

public readonly struct DeflateAction
{
    public readonly DeflateActionKind Kind;

    public readonly ZFlushValue? FlushValue;

    public static DeflateAction CallDeflate(ZFlushValue flushValue)
    {
        return new(DeflateActionKind.CallDeflate, flushValue);
    }

    private DeflateAction(DeflateActionKind kind, ZFlushValue? flushValue)
    {
        Kind = kind;
        FlushValue = flushValue;
    }

    public bool TryGetDeflate([NotNullWhen(true)] out ZFlushValue? flushValue)
    {
        flushValue = FlushValue;
        return Kind == DeflateActionKind.CallDeflate;
    }
}
