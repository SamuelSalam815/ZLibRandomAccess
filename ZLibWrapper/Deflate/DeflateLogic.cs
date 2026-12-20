using System.Diagnostics;
using ZLibBindings.Constants;
using ZLibBindings.State;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

/// <summary>
/// Pure class for driving logic on what to do when decompressing
/// </summary>
/// <param name="State"></param>
public readonly record struct DeflateLogic(DeflateLogicState State)
{
    public DeflateLogicDecision Decide(
        DeflateCallResult? lastDeflateCall,
        DeflateStreamView streamView,
        bool reachedEndOfInput)
    {
        GuardAgainstNeedDictionary(lastDeflateCall);
        GuardAgainstBufferError(lastDeflateCall);
        return State switch
        {
            DeflateLogicState.Uninitialized => new DeflateLogicDecision(
                TransitionTo(DeflateLogicState.Compressing),
                DeflateAction.Initialize),
            DeflateLogicState.Compressing => DecideWhenCompressing(
                lastDeflateCall,
                streamView,
                reachedEndOfInput),
            DeflateLogicState.Finishing => DecideWhenFinishingStream(
                lastDeflateCall,
                streamView),
            DeflateLogicState.Finished => throw new InvalidOperationException(
                "Calling decide when the stream has finished is an invalid operation!"),
            _ => throw new ArgumentOutOfRangeException(
                nameof(State),
                State,
                null)
        };
    }

    private DeflateLogicDecision DecideWhenCompressing(
        DeflateCallResult? lastDeflateCall,
        DeflateStreamView streamView,
        bool reachedEndOfInput)
    {
        if (reachedEndOfInput)
        {
            return new DeflateLogicDecision(
                TransitionTo(DeflateLogicState.Finishing),
                DeflateAction.CallDeflate(ZFlushValue.Z_FINISH));
        }

        if (streamView.AvailableOutputSpace == 0)
        {
            return new DeflateLogicDecision(
                KeepCurrentState(),
                DeflateAction.MakeRoomInOutputBuffer);
        }

        if (streamView.AvailableInputSpace == 0)
        {
            return new DeflateLogicDecision(
                KeepCurrentState(),
                DeflateAction.MakeRoomInInputBuffer);
        }

        if (lastDeflateCall?.ReturnCode is null or NonFatalReturnCode.Z_OK)
        {
            return new DeflateLogicDecision(
                KeepCurrentState(),
                DeflateAction.CallDeflate(ZFlushValue.Z_NO_FLUSH));
        }

        throw new UnreachableException(
            "Expected all state-parameter combinations to be exhaustively handled by this point.");
    }

    private DeflateLogicDecision DecideWhenFinishingStream(
        DeflateCallResult? lastDeflateCall,
        DeflateStreamView streamView)
    {
        if (lastDeflateCall?.FlushValue is not (null or ZFlushValue.Z_FINISH))
        {
            throw new ArgumentException(
                $"Expected flush value to be {ZFlushValue.Z_FINISH} until the stream is finished, but found flush value '{lastDeflateCall?.FlushValue}' instead.'");
        }

        if (streamView.AvailableOutputSpace == 0)
        {
            return new DeflateLogicDecision(
                KeepCurrentState(),
                DeflateAction.MakeRoomInOutputBuffer
            );
        }

        return lastDeflateCall?.ReturnCode switch
        {
            NonFatalReturnCode.Z_OK => new DeflateLogicDecision(
                KeepCurrentState(),
                DeflateAction.CallDeflate(ZFlushValue.Z_FINISH)),
            NonFatalReturnCode.Z_STREAM_END => new DeflateLogicDecision(
                TransitionTo(DeflateLogicState.Finished),
                DeflateAction.BookKeep(BookKeepingAction.Complete)),
            _ => throw new UnreachableException(
                "Expected all state-parameter combinations to be exhaustively handled by this point.")
        };
    }

    private void GuardAgainstNeedDictionary(DeflateCallResult? lastDeflateCall)
    {
        if (lastDeflateCall?.ReturnCode is NonFatalReturnCode.Z_NEED_DICT)
        {
            throw new UnreachableException(
                "The NEED_DICT return code was thought to be impossible during deflation!");
        }
    }

    private void GuardAgainstBufferError(DeflateCallResult? lastDeflateCall)
    {
        if (lastDeflateCall?.ReturnCode is NonFatalReturnCode.Z_BUF_ERROR)
        {
            throw new UnreachableException(
                "It was assumed that correct management of buffers can avoid this return code from being encountered. " +
                "Either buffer size was not managed properly, or this assumption was wrong.");
        }
    }

    private static DeflateLogic TransitionTo(DeflateLogicState state)
    {
        return new DeflateLogic(state);
    }

    private DeflateLogic KeepCurrentState()
    {
        return this;
    }
}

/// <summary>
/// A view of <see cref="z_stream_s"/> containing only the information required
/// by see <see cref="DeflateLogic"/>
/// </summary>
/// <param name="AvailableInputSpace"></param>
/// <param name="AvailableOutputSpace"></param>
public record struct DeflateStreamView(
    uint AvailableInputSpace,
    uint AvailableOutputSpace);

public readonly record struct DeflateCallResult(
    ZFlushValue FlushValue,
    NonFatalReturnCode ReturnCode
);

/// <summary>
/// Current state of the <see cref="DeflateLogic"/>.
/// Could be replaced by abstract class/inheritance. Not done here to avoid allocations.
/// </summary>
public enum DeflateLogicState
{
    Uninitialized = 0,

    Compressing,

    Finishing,

    Finished
}

/// <summary>
/// The result of deciding which action to take during compression.
/// </summary>
/// <param name="NewLogic"></param>
/// <param name="Action"></param>
public record struct DeflateLogicDecision(
    DeflateLogic NewLogic,
    DeflateAction Action);
