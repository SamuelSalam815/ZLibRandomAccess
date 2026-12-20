namespace ZLibWrapper.Deflate;

/// <summary>
/// An instruction from <see cref="DeflateLogic"/> for execution by code that
/// actually performs mutation
/// </summary>
public enum BookKeepingAction
{
    Throw = -1,

    Initialize = 0,

    MakeRoomInInputBuffer,

    MakeRoomInOutputBuffer,

    Complete,
}
