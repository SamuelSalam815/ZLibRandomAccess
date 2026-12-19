using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

public struct DeflateLogic
{
    public DeflateLogicDecision Decide(DeflateState state)
    {
        return new DeflateLogicDecision(
            DeflateLogicStatus.Uninitialized,
            DeflateLogicAction.Initialize);
    }
}

public record struct DeflateState(
    NonFatalReturnCode? LastReturnCode,
    int availableInputSpace,
    int availableOutputSpace);

public enum DeflateLogicStatus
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
    DeflateLogicStatus NewStatus,
    DeflateLogicAction Action);
