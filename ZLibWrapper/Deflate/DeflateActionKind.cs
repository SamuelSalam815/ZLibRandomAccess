namespace ZLibWrapper.Deflate;

/// <summary>
/// An instruction from <see cref="DeflateLogic"/> for execution by code that
/// actually performs mutation
/// </summary>
public enum DeflateActionKind
{
    Initialize = 0,

    CallDeflate = 1,

    MakeRoomInInputBuffer = 2,

    MakeRoomInOutputBuffer = 3,

    Throw = -1
}
