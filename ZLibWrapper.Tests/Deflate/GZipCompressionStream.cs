using System;
using System.IO;
using System.IO.Compression;
using System.Reflection.Metadata;
using System.Runtime.InteropServices;
using ZLibBindings;
using ZLibBindings.Constants;
using ZLibBindings.State;
using ZLibWrapper.Deflate;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Tests.Deflate;

public unsafe class GZipCompressionStream : StreamWithLeaveOpenFlag
{
    private DeflateLogic _logic =  new DeflateLogic();

    private DeflateCallResult? _lastDeflateCallResult = null;

    private z_stream_s* stream;

    private DeflateStreamView StreamView => new DeflateStreamView(
        (int)stream->avail_in,
        (int)stream->avail_out);

    private readonly Stream _outputStream;

    public GZipCompressionStream(Stream outputStream, bool leaveOpen = false) : base(leaveOpen)
    {
        _outputStream = outputStream;
        stream = (z_stream_s*)Marshal.AllocHGlobal(sizeof(z_stream_s));
    }

    public override void Flush()
    {
        throw new System.NotImplementedException();
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new System.NotImplementedException();
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new System.NotImplementedException();
    }

    public override void SetLength(long value)
    {
        throw new System.NotImplementedException();
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        var result = _logic.Decide(_lastDeflateCallResult, StreamView, false);
        _logic = result.NewLogic;
        if (result.Action.TryGetBookKeeping(out var bookKeeping) &&
            bookKeeping == BookKeepingAction.Initialize)
        {
            stream->zalloc = null;
            stream->zfree = null;
            stream->opaque = null;
            ZLibLowLevelBindings.deflateInit2(
                stream,
                ZCompressionLevel.Z_DEFAULT_COMPRESSION,
                ZDeflateCompressionMethod.Z_DEFLATED,
                ZWindowBits.WindowSize32Kb | ZWindowBits.GZipStream)
                .GuardAgainstFatalErrors(stream);
        }

        throw new NotImplementedException();
    }

    public override bool CanRead { get; } = false;
    public override bool CanSeek { get; } = false;
    public override bool CanWrite =>
        _logic.State is not (DeflateLogicState.Finished
            or DeflateLogicState.Finishing);
    public override long Length { get; }
    public override long Position { get; set; }

    protected override void OnDisposeAndNotLeavingOpen()
    {
        _outputStream.Dispose();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (stream != null)
        {
            Marshal.FreeHGlobal((nint)stream);
            stream = null;
        }
        base.Dispose(isDisposing);
    }
}
