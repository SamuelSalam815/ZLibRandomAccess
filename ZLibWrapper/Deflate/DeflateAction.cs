using System.Diagnostics.CodeAnalysis;
using ZLibBindings.Constants;

namespace ZLibWrapper.Deflate;

public readonly struct DeflateAction
{
    public readonly DeflateActionKind Kind;

    public readonly ZFlushValue? FlushValue;

    public static DeflateAction CallDeflate(ZFlushValue flushValue)
    {
        return new DeflateAction(DeflateActionKind.CallDeflate, flushValue);
    }

    public static DeflateAction PerformBookKeeping(DeflateActionKind kind)
    {
        if (kind == DeflateActionKind.CallDeflate)
        {
            throw new Exception($"{kind} is a call deflate");
        }

        return new DeflateAction(kind, null);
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
