using System.Diagnostics.CodeAnalysis;
using ZLibBindings.Constants;

namespace ZLibWrapper.Deflate;

public readonly record struct DeflateAction
{
    public readonly BookKeepingAction? BookKeepingAction;

    public readonly ZFlushValue? FlushValue;

    public static DeflateAction Initialize => BookKeep(Deflate.BookKeepingAction.Initialize);
    public static DeflateAction MakeRoomInInputBuffer => BookKeep(Deflate.BookKeepingAction.MakeRoomInInputBuffer);
    public static DeflateAction MakeRoomInOutputBuffer => BookKeep(Deflate.BookKeepingAction.MakeRoomInOutputBuffer);

    public static DeflateAction CallDeflate(ZFlushValue flushValue)
    {
        return new DeflateAction(null, flushValue);
    }

    public static DeflateAction BookKeep(BookKeepingAction action)
    {
        return new DeflateAction(action, null);
    }

    private DeflateAction(BookKeepingAction? bookKeepingAction, ZFlushValue? flushValue)
    {
        BookKeepingAction = bookKeepingAction;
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
        action = BookKeepingAction;
        return action != null;
    }
}
