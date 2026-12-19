using ZLibBindings.State;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

/// <summary>
/// Pure class for driving logic on what to do when decompressing
/// </summary>
/// <param name="state"></param>
public readonly struct DeflateLogic(DeflateLogicState state)
{
    public DeflateLogicDecision Decide(
        NonFatalReturnCode? lastReturnCode,
        DeflateStreamView streamView)
    {
        GuardAgainstNeedDictionary(lastReturnCode);
        switch (state)
        {
            case DeflateLogicState.Uninitialized:
                return DecideWhenUninitialized(lastReturnCode, streamView);
            case DeflateLogicState.Decompressing:
                return DecideWhenDecompressing(lastReturnCode, streamView);
            case DeflateLogicState.Finishing:
                return DecideWhenFinishingStream(lastReturnCode, streamView);
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(state),
                    state,
                    null);
        }
    }

    private void GuardAgainstNeedDictionary(NonFatalReturnCode? lastReturnCode)
    {
        if (lastReturnCode is NonFatalReturnCode.Z_NEED_DICT)
        {
            throw new NotSupportedException(
                "The use of dictionaries for better compression is not supported!");
        }
    }

    private DeflateLogicDecision DecideWhenUninitialized(
        NonFatalReturnCode? lastReturnCode,
        DeflateStreamView streamView)
    {
        if (lastReturnCode is not null)
        {
            throw new Exception(
                "Unexpectedly received previous return value while in uninitialized state!");
        }

        return new DeflateLogicDecision(
            this,
            DeflateLogicAction.Initialize);
    }

    private DeflateLogicDecision DecideWhenDecompressing(
        NonFatalReturnCode? lastReturnCode,
        DeflateStreamView streamView)
    {
        if (streamView.AvailableOutputSpace == 0)
        {
            return new DeflateLogicDecision(
                this,
                DeflateLogicAction.MakeRoomInOutputBuffer);
        }

        if (streamView.AvailableInputSpace == 0)
        {
            return new DeflateLogicDecision(
                this,
                DeflateLogicAction.MakeRoomInInputBuffer);
        }

        return new DeflateLogicDecision(
            this,
            DeflateLogicAction.CallDeflate);
    }

    private DeflateLogicDecision DecideWhenFinishingStream(
        NonFatalReturnCode? lastReturnCode,
        DeflateStreamView streamView)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// A view of <see cref="z_stream_s"/> containing only the information required
/// by see <see cref="DeflateLogic"/>
/// </summary>
/// <param name="AvailableInputSpace"></param>
/// <param name="AvailableOutputSpace"></param>
public record struct DeflateStreamView(
    int AvailableInputSpace,
    int AvailableOutputSpace);

/// <summary>
/// Current state of the <see cref="DeflateLogic"/>.
/// Could be replaced by abstract class/inheritance. Not done here to avoid allocations.
/// </summary>
public enum DeflateLogicState
{
    Uninitialized = 0,

    Decompressing,

    Finishing
}

/// <summary>
/// An instruction from <see cref="DeflateLogic"/> for execution by code that
/// actually performs mutation
/// </summary>
public enum DeflateLogicAction
{
    Initialize = 1,

    CallDeflate = 2,

    MakeRoomInInputBuffer = 3,

    MakeRoomInOutputBuffer = 4,

    Throw = -1
}

/// <summary>
/// The result of deciding which action to take during compression.
/// </summary>
/// <param name="NewLogic"></param>
/// <param name="Action"></param>
public record struct DeflateLogicDecision(
    DeflateLogic NewLogic,
    DeflateLogicAction Action);
