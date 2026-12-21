using System.Runtime.InteropServices;
using ZLibBindings.State;

namespace ZLibWrapper.Deflate;

public unsafe class ZStreamHandle : SafeHandle
{
    public z_stream_s* Stream => (z_stream_s*)handle;
    public ZStreamHandle() : base(IntPtr.Zero, true)
    {
        handle = (nint)NativeMemory.AllocZeroed((nuint)sizeof(z_stream_s));
    }

    protected override bool ReleaseHandle()
    {
        NativeMemory.Free((void*)handle);
        SetHandleAsInvalid();
        return true;
    }

    public override bool IsInvalid => handle == IntPtr.Zero;

    public void ClearInputOutputPointers(z_stream_s* stream)
    {
        stream->next_in = null;
        stream->next_out = null;
        stream->avail_in = 0;
        stream->avail_out = 0;
    }

    public void SetInputBuffer(
        z_stream_s* stream,
        byte* input,
        int length)
    {
        stream->next_in = input;
        checked
        {
            stream->avail_in = (uint)length;
        }
    }

    public void SetOutputBuffer(
        z_stream_s* stream,
        byte* output,
        int length)
    {
        stream->next_out = output;
        checked
        {
            stream->avail_out = (uint)length;
        }
    }


}
