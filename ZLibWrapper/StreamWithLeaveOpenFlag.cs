namespace ZLibWrapper;

public abstract class StreamWithLeaveOpenFlag(bool leaveOpen) : Stream
{
    protected abstract void OnDisposeAndNotLeavingOpen();

    protected override void Dispose(bool disposing)
    {
        if (disposing && !leaveOpen)
        {
            OnDisposeAndNotLeavingOpen();
        }
    }
}
