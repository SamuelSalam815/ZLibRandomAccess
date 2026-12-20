using System.Diagnostics.CodeAnalysis;
using ZLibBindings.Constants;

namespace ZLibWrapper.Deflate;

public readonly struct DeflateAction
{
    public readonly DeflateActionKind Kind;

    public readonly ZFlushValue? FlushValue;

    public bool TryGetDeflate([NotNullWhen(true)] ZFlushValue? flushValue = null)
    {
        return false;
    }
}
