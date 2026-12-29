using System.Runtime.InteropServices;
using ZLibBindings.State;

namespace ZLibWrapper;

public unsafe class ZStreamHandle : SafeHandle
{
    public z_stream_s* Stream => (z_stream_s*)handle;

    public int UnusedInputBytes => checked((int)Stream->avail_in);

    public int UnusedOutputBytes => checked((int)Stream->avail_out);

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

    public void ClearInputOutputPointers()
    {
        Stream->next_in = null;
        Stream->next_out = null;
        Stream->avail_in = 0;
        Stream->avail_out = 0;
    }

    public void SetInputBuffer(
        byte* input,
        int length)
    {
        Stream->next_in = input;
        checked
        {
            Stream->avail_in = (uint)length;
        }
    }

    public void SetOutputBuffer(
        byte* output,
        int length)
    {
        Stream->next_out = output;
        checked
        {
            Stream->avail_out = (uint)length;
        }
    }
}
