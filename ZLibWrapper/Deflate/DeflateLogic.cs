using System.Diagnostics;
using ZLibBindings.Constants;
using ZLibBindings.State;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

/// <summary>
/// Pure class for driving logic on what to do when decompressing
/// </summary>
/// <param name="state"></param>
public readonly struct DeflateLogic(DeflateLogicState state)
{
    public DeflateLogicState State => state;

    public DeflateLogicDecision Decide(
        DeflateCallResult? lastDeflateCall,
        DeflateStreamView streamView,
        bool reachedEndOfInput)
    {
        GuardAgainstNeedDictionary(lastDeflateCall);
        GuardAgainstBufferError(lastDeflateCall);
        switch (state)
        {
            case DeflateLogicState.Uninitialized:
                return new DeflateLogicDecision(
                    this,
                    DeflateAction.Initialize);
            case DeflateLogicState.Compressing:
                return DecideWhenCompressing(
                    Require(lastDeflateCall),
                    streamView,
                    reachedEndOfInput);
            case DeflateLogicState.Finishing:
                return DecideWhenFinishingStream(
                    Require(lastDeflateCall),
                    streamView,
                    reachedEndOfInput);
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(state),
                    state,
                    null);
        }
    }

    private void GuardAgainstBufferError(DeflateCallResult? lastDeflateCall)
    {
        if (lastDeflateCall?.ReturnCode is NonFatalReturnCode.Z_BUF_ERROR)
        {
            throw new UnreachableException(
                "Correct");
        }
    }

    private DeflateCallResult Require(DeflateCallResult? lastDeflateCall)
    {
        if (lastDeflateCall is not null)
        {
            return lastDeflateCall.Value;
        }

        throw new ArgumentException(
            $"The current state ('{state}') requires the results from the last call to deflate, but results were found to be null.");
    }

    private void GuardAgainstNeedDictionary(DeflateCallResult? lastDeflateCall)
    {
        if (lastDeflateCall?.ReturnCode is NonFatalReturnCode.Z_NEED_DICT)
        {
            throw new UnreachableException(
                "The NEED_DICT return code was thought to be impossible during deflation!");
        }
    }

    private DeflateLogicDecision DecideWhenCompressing(
        DeflateCallResult lastDeflateCall,
        DeflateStreamView streamView,
        bool reachedEndOfInput)
    {
        if (reachedEndOfInput)
        {
            return new DeflateLogicDecision(
                new DeflateLogic(DeflateLogicState.Finishing),
                DeflateAction.CallDeflate(ZFlushValue.Z_FINISH));
        }

        if (streamView.AvailableOutputSpace == 0)
        {
            return new DeflateLogicDecision(
                this,
                DeflateAction.MakeRoomInOutputBuffer);
        }

        if (streamView.AvailableInputSpace == 0)
        {
            return new DeflateLogicDecision(
                this,
                DeflateAction.MakeRoomInInputBuffer);
        }

        return new DeflateLogicDecision(
            this,
            DeflateAction.CallDeflate(ZFlushValue.Z_NO_FLUSH));
    }

    private DeflateLogicDecision DecideWhenFinishingStream(
        DeflateCallResult lastDeflateCall,
        DeflateStreamView streamView,
        bool reachedEndOfInput)
    {
        if (!reachedEndOfInput)
        {
            throw new ArgumentException(
                $"Expected end of input to be reached while in state '{state}', but arguments indicate otherwise.");
        }

        if (streamView.AvailableOutputSpace == 0)
        {
            return new DeflateLogicDecision(
                this,
                DeflateAction.MakeRoomInOutputBuffer
            );
        }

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

    Finishing
}

/// <summary>
/// The result of deciding which action to take during compression.
/// </summary>
/// <param name="NewLogic"></param>
/// <param name="Action"></param>
public record struct DeflateLogicDecision(
    DeflateLogic NewLogic,
    DeflateAction Action);
