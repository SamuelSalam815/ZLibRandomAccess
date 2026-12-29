using ZLibBindings;
using ZLibBindings.Constants;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Deflate;

public unsafe class GZipCompressionStream : StreamWithLeaveOpenFlag
{
    private readonly ZStreamHandle _stream = new();

    private readonly byte[] _outputBuffer = GC.AllocateArray<byte>(1024, true);

    private readonly Stream _outputStream;

    private readonly int? _accessPointByteInterval;

    private int _bytesReadSinceAccessPoint;

    private long _uncompressedBytesWritten;

    private long _compressedBytesWritten;

    /// <summary>
    /// Raised after each full flush, once the compressed bytes up to the access
    /// point have been written to the output stream.
    /// </summary>
    public event EventHandler<AccessPointOffset>? AccessPointCreated;

    /// <param name="accessPointByteInterval">
    /// Uncompressed bytes between full flush access points, or
    /// <see langword="null"/> to never full flush.
    /// </param>
    public GZipCompressionStream(
        Stream outputStream,
        bool leaveOpen = false,
        int? accessPointByteInterval = null) :
        base(leaveOpen)
    {
        if (accessPointByteInterval is { } interval)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(interval);
        }

        _outputStream = outputStream;
        _accessPointByteInterval = accessPointByteInterval;
        ZLibLowLevelBindings.deflateInit2(
                _stream.Stream,
                ZCompressionLevel.Z_DEFAULT_COMPRESSION,
                ZDeflateCompressionMethod.Z_DEFLATED,
                ZWindowBits.WindowSize32Kb | ZWindowBits.GZipStream)
            .AssertIsOk();
    }

    public override void Flush()
    {
        _outputStream.Flush();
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
        ArgumentNullException.ThrowIfNull(buffer);
        fixed (byte* bufferPtr = buffer.AsSpan(offset, count))
        {
            var bytesPending = count;
            // do/while so a zero-length write still pumps once, as before.
            do
            {
                var chunk = FullFlushAccessPointSpacer.DecideNextChunk(
                    _accessPointByteInterval,
                    _bytesReadSinceAccessPoint,
                    bytesPending);
                Pump(
                    bufferPtr + (count - bytesPending),
                    chunk.ByteCount,
                    chunk.RequestType);
                _bytesReadSinceAccessPoint = chunk.BytesReadSinceAccessPoint;
                bytesPending -= chunk.ByteCount;
                _uncompressedBytesWritten += chunk.ByteCount;
                if (chunk.TerminatesAccessPoint)
                {
                    AccessPointCreated?.Invoke(
                        this,
                        new AccessPointOffset(
                            _uncompressedBytesWritten,
                            _compressedBytesWritten));
                }
            } while (bytesPending > 0);
        }
    }

    private void Pump(
        byte* inputBuffer,
        int inputBufferSize,
        DeflateRequestType requestType)
    {
        var logic = new DeflateLogic(requestType);
        _stream.SetInputBuffer(inputBuffer, inputBufferSize);
        NonFatalReturnCode? lastReturnCode = null;
        fixed (byte* outputBufferPtr = _outputBuffer)
        {
            while (logic.ShouldContinue(
                       lastReturnCode,
                       _stream.Stream->avail_in,
                       _stream.Stream->avail_out))
            {
                _stream.SetOutputBuffer(outputBufferPtr, _outputBuffer.Length);
                var flushValue = logic.GetFlushValue();
                lastReturnCode = ZLibLowLevelBindings
                    .deflate(_stream.Stream, flushValue)
                    .GuardAgainstFatalErrors(_stream.Stream);
                checked
                {
                    var numberOfBytesWritten = (int)(_outputBuffer.Length -
                        _stream.Stream->avail_out);
                    _outputStream.Write(_outputBuffer, 0, numberOfBytesWritten);
                    _compressedBytesWritten += numberOfBytesWritten;
                }
            }
        }
    }

    public override bool CanRead => false;
    public override bool CanSeek => false;
    public override bool CanWrite => !_stream.IsClosed;
    public override long Length => _outputStream.Length;
    public override long Position { get; set; }

    protected override void OnDisposeAndNotLeavingOpen()
    {
        _outputStream.Dispose();
    }

    protected override void Dispose(bool isDisposing)
    {
        if (!_stream.IsClosed)
        {
            Pump(null, 0, DeflateRequestType.Close);
            ZLibLowLevelBindings.deflateEnd(_stream.Stream);
            _stream.Dispose();
        }

        base.Dispose(isDisposing);
    }
}
