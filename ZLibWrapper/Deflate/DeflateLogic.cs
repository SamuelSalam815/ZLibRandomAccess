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
        switch (state)
        {
            case DeflateLogicState.Uninitialized:
                if (lastReturnCode is not null)
                {
                    throw new Exception(
                        "Unexpectedly received previous return value while in uninitialized state!");
                }
                return new DeflateLogicDecision(
                    this,
                    DeflateLogicAction.Initialize);
            case DeflateLogicState.Decompressing:
                return new DeflateLogicDecision(
                    this,
                    DeflateLogicAction.MakeRoomInOutputBuffer);
            case DeflateLogicState.End:
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(state),
                    state,
                    null);
        }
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

    End
}

/// <summary>
/// An instruction from <see cref="DeflateLogic"/> for execution by code that
/// actually performs mutation
/// </summary>
public enum DeflateLogicAction
{
    Initialize = 1,
    MakeRoomInInputBuffer = 2,
    MakeRoomInOutputBuffer = 3,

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
