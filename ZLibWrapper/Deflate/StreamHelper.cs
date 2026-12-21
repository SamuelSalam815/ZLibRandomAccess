using ZLibBindings.State;

namespace ZLibWrapper.Deflate;

unsafe public static class StreamHelper
{
    public static void ClearInputOutputPointers(z_stream_s* stream)
    {
        stream->next_in = null;
        stream->next_out = null;
        stream->avail_in = 0;
        stream->avail_out = 0;
    }

    public static void SetInputBuffer(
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

    public static void SetOutputBuffer(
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
