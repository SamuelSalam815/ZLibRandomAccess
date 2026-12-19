using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

public readonly struct DeflateLogic(DeflateLogicStage stage)
{
    public DeflateLogicDecision Decide(
        NonFatalReturnCode? lastReturnCode,
        DeflateStreamView streamView)
    {
        switch (stage)
        {
            case DeflateLogicStage.Uninitialized:
                if (lastReturnCode is not null)
                {
                    throw new Exception(
                        "Unexpectedly received previous return value while in uninitialized state!");
                }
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

/// <summary>
///
/// </summary>
/// <param name="AvailableInputSpace"></param>
/// <param name="AvailableOutputSpace"></param>
public record struct DeflateStreamView(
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
