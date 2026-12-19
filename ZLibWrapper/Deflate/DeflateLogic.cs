using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

public readonly struct DeflateLogic(DeflateLogicStage stage)
{
    public DeflateLogicDecision Decide(
        NonFatalReturnCode? lastReturnCode,
        DeflateState state)
    {
        switch (stage)
        {
            case DeflateLogicStage.Uninitialized:
                return new DeflateLogicDecision(
                    this,
                    DeflateLogicAction.Initialize);
            case DeflateLogicStage.Decompressing:
            case DeflateLogicStage.End:
            default:
                throw new ArgumentOutOfRangeException(
                    nameof(stage),
                    stage,
                    null);
        }
    }
}

public record struct DeflateState(
    int AvailableInputSpace,
    int AvailableOutputSpace);

public enum DeflateLogicStage
{
    Uninitialized = 0,

    Decompressing,

    End
}

public enum DeflateLogicAction
{
    Initialize = 1,

    Throw = -1
}

public record struct DeflateLogicDecision(
    DeflateLogic NextStep,
    DeflateLogicAction Action);
