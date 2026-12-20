using System.Diagnostics.CodeAnalysis;
using ZLibBindings.Constants;

namespace ZLibWrapper.Deflate;

public readonly struct DeflateAction
{
    public readonly BookKeepingAction? BookKeeping;

    public readonly ZFlushValue? FlushValue;

    public static DeflateAction CallDeflate(ZFlushValue flushValue)
    {
        return new DeflateAction(null, flushValue);
    }

    public static DeflateAction PerformBookKeeping(BookKeepingAction action)
    {
        return new DeflateAction(action, null);
    }

    private DeflateAction(BookKeepingAction? bookKeeping, ZFlushValue? flushValue)
    {
        BookKeeping = bookKeeping;
        FlushValue = flushValue;
    }

    public bool TryGetDeflate([NotNullWhen(true)] out ZFlushValue? flushValue)
    {
        flushValue = FlushValue;
        return flushValue != null;
    }

    public bool TryGetBookKeeping(
        [NotNullWhen(true)] out BookKeepingAction? action)
    {
        action = BookKeeping;
        return action != null;
    }
}
