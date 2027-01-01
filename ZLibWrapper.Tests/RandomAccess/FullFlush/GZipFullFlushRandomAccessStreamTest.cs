using System;
using System.IO;
using System.Linq;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Deflate;
using ZLibWrapper.Inflate;

using ZLibWrapper.RandomAccess.FullFlush;

namespace ZLibWrapper.Tests.RandomAccess.FullFlush;

[TestClass]
[TestSubject(typeof(GZipFullFlushRandomAccessStream))]
public class GZipFullFlushRandomAccessStreamTest
{
    private const int Interval = 10_000;

    private const int HalfInterval = Interval / 2;

    // Access points at 0, 1, 2 and 3 intervals, then data after the last one.
    private const int PayloadLength = 3 * Interval + HalfInterval;

    private const int ShorterPayloadLength = Interval + HalfInterval;

    private static readonly byte[] Payload = CreatePayload();

    private static readonly byte[] CompressedPayload;

    private static readonly FullFlushAccessPointIndex PayloadIndex;

    static GZipFullFlushRandomAccessStreamTest()
    {
        (CompressedPayload, PayloadIndex) = Compress(Payload);
    }

    [TestMethod]
    [DataRow(PayloadLength, 0, DisplayName = "target is the start of the data")]
    [DataRow(PayloadLength, Interval - 1, DisplayName = "target is one byte before a point")]
    [DataRow(PayloadLength, Interval, DisplayName = "target is a point")]
    [DataRow(PayloadLength, Interval + 1, DisplayName = "target is one byte after a point")]
    [DataRow(PayloadLength, PayloadLength - 1, DisplayName = "target is the last byte")]
    [DataRow(PayloadLength, PayloadLength, DisplayName = "target is the end of the data")]
    [DataRow(PayloadLength, PayloadLength + 1, DisplayName = "target is past the end of the data")]
    [DataRow(Interval, Interval, DisplayName = "target is a point at the end of the data")]
    [DataRow(0, 0, DisplayName = "data is empty")]
    public void CopyTo_ReturnsDataFromTargetToEnd(int payloadLength, int target)
    {
        var payload = Payload[..payloadLength];
        var (compressed, index) = Compress(payload);
        using var reader = new GZipFullFlushRandomAccessStream(new MemoryStream(compressed), index);

        reader.Position = target;

        ReadToEnd(reader).ShouldBe(payload.Skip(target));
    }

    [TestMethod]
    public void Read_ReturnsDataAtEachTarget_WhenSeekingInAnyOrder()
    {
        const int readSize = 50;
        const int middle = 2 * Interval + HalfInterval;
        const int earlierInterval = HalfInterval;
        const int shortlyAfterLastRead = earlierInterval + readSize + 1;
        const int acrossAPoint = 2 * Interval - readSize / 2;
        const int endOfData = PayloadLength - readSize;
        using var reader = CreateReader(new MemoryStream(CompressedPayload));
        var buffer = new byte[readSize];

        foreach (var target in new[]
                 {
                     middle,
                     earlierInterval,
                     shortlyAfterLastRead,
                     acrossAPoint,
                     endOfData,
                     0,
                 })
        {
            reader.Seek(target, SeekOrigin.Begin).ShouldBe(target);
            reader.ReadExactly(buffer);

            buffer.ShouldBe(Payload[target..(target + readSize)]);
            reader.Position.ShouldBe(target + readSize);
        }
    }

    [TestMethod]
    public void Read_DoesNotUseDataBeforeTheAccessPoint()
    {
        const int target = 2 * Interval + HalfInterval;
        var accessPoint = PayloadIndex.FindAtOrBefore(target);
        var compressed = CompressedPayload.ToArray();
        Array.Clear(compressed, 0, (int)accessPoint.OffsetInCompressedStream);
        using var reader = CreateReader(new MemoryStream(compressed));

        reader.Position = target;

        ReadToEnd(reader).ShouldBe(Payload[target..]);
    }

    [TestMethod]
    public void Read_StartsAtAnAccessPointOnce_WhenReadsAreSequential()
    {
        const int readSize = 100;
        var input = new ObservedStream(CompressedPayload);
        using var reader = CreateReader(input);
        var buffer = new byte[readSize];

        for (var offset = 0; offset < PayloadLength; offset += readSize)
        {
            reader.ReadExactly(buffer);
        }

        input.PositionChanges.ShouldBe(1);
    }

    [TestMethod]
    public void Read_ReturnsPayload_WhenInputArrivesInShortReads()
    {
        const int shortReadInputSize = 3;
        const int target = Interval + HalfInterval;
        var input = new ObservedStream(CompressedPayload)
        {
            MaxReadSize = shortReadInputSize,
        };
        using var reader = CreateReader(input);

        reader.Position = target;

        ReadToEnd(reader).ShouldBe(Payload[target..]);
    }

    [TestMethod]
    public void Read_ReturnsEarlierData_AfterReadingTruncatedDataFailed()
    {
        const int bytesKeptAfterLastPoint = 20;
        const int truncatedTarget = PayloadLength - 1;
        const int intactTarget = Interval + HalfInterval;
        var truncatedLength =
            (int)PayloadIndex[^1].OffsetInCompressedStream + bytesKeptAfterLastPoint;
        using var reader = CreateReader(
            new MemoryStream(CompressedPayload[..truncatedLength]));

        reader.Position = truncatedTarget;
        Should.Throw<InvalidDataException>(() => reader.ReadByte());

        reader.Position = intactTarget;
        reader.ReadByte().ShouldBe(Payload[intactTarget]);
    }

    [TestMethod]
    [DataRow(ShorterPayloadLength, DisplayName = "target is at the actual end of the data")]
    [DataRow(ShorterPayloadLength + 1, DisplayName = "target is past the actual end of the data")]
    public void Read_ThrowsInvalidData_WhenDataIsShorterThanTheIndexLength(int target)
    {
        // Less than one interval longer, so both indexes have the same points.
        const int indexedLength = ShorterPayloadLength + HalfInterval - 1;
        var (compressed, _) = Compress(Payload[..ShorterPayloadLength]);
        var (_, longerIndex) = Compress(Payload[..indexedLength]);
        using var reader = new GZipFullFlushRandomAccessStream(new MemoryStream(compressed), longerIndex);

        reader.Position = target;

        Should.Throw<InvalidDataException>(() => reader.ReadByte());
    }

    [TestMethod]
    public void Length_IsUncompressedLength_WithoutReadingInput()
    {
        var input = new ObservedStream(CompressedPayload);
        using var reader = CreateReader(input);

        reader.Length.ShouldBe(PayloadLength);

        input.PositionChanges.ShouldBe(0);
    }

    [TestMethod]
    [DataRow(1, SeekOrigin.Begin, 1)]
    [DataRow(1, SeekOrigin.Current, Interval + 1)]
    [DataRow(-1, SeekOrigin.Current, Interval - 1)]
    [DataRow(-1, SeekOrigin.End, PayloadLength - 1)]
    public void Seek_MovesPositionRelativeToOrigin(
        int offset,
        SeekOrigin origin,
        int expectedPosition)
    {
        using var reader = CreateReader(new MemoryStream(CompressedPayload));
        reader.Position = Interval;

        reader.Seek(offset, origin).ShouldBe(expectedPosition);

        reader.Position.ShouldBe(expectedPosition);
    }

    [TestMethod]
    public void Seek_ThrowsAndKeepsPosition_WhenTargetIsBeforeTheStart()
    {
        using var reader = CreateReader(new MemoryStream(CompressedPayload));
        reader.Position = Interval;

        Should.Throw<IOException>(() => reader.Seek(-1, SeekOrigin.Begin));

        reader.Position.ShouldBe(Interval);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Dispose_ClosesInput_UnlessLeaveOpenIsTrue(bool leaveOpen)
    {
        var input = new MemoryStream(CompressedPayload);
        var reader = new GZipFullFlushRandomAccessStream(input, PayloadIndex, leaveOpen);

        reader.Dispose();

        input.CanRead.ShouldBe(leaveOpen);
    }

    [TestMethod]
    public void Read_ThrowsObjectDisposed_WhenStreamIsDisposed()
    {
        var reader = CreateReader(new MemoryStream(CompressedPayload));
        reader.Dispose();

        Should.Throw<ObjectDisposedException>(() => reader.ReadByte());
    }

    [TestMethod]
    public void Dispose_DoesNotThrow_WhenCalledTwice()
    {
        var reader = CreateReader(new MemoryStream(CompressedPayload));
        reader.Dispose();

        Should.NotThrow(() => reader.Dispose());
    }

    private static GZipFullFlushRandomAccessStream CreateReader(Stream compressed) =>
        new(compressed, PayloadIndex);

    // Few different byte values make data that deflate compresses with matches,
    // not only with stored blocks.
    private static byte[] CreatePayload()
    {
        const int randomSeed = 42;
        const int distinctByteValues = 4;
        var random = new Random(randomSeed);
        return Enumerable.Range(0, PayloadLength)
            .Select(_ => (byte)random.Next(distinctByteValues))
            .ToArray();
    }

    private static (byte[] Compressed, FullFlushAccessPointIndex Index) Compress(byte[] payload)
    {
        var builder = new FullFlushAccessPointIndex.Builder();
        var output = new MemoryStream();
        var stream = new GZipCompressionStream(output, true, Interval);
        stream.AccessPointCreated += (_, point) => builder.Add(point);
        stream.Write(payload, 0, payload.Length);
        stream.Dispose();

        return (output.ToArray(), builder.Build(stream.UncompressedBytesWritten));
    }

    private static byte[] ReadToEnd(Stream stream)
    {
        using var output = new MemoryStream();
        stream.CopyTo(output);
        return output.ToArray();
    }

    private sealed class ObservedStream(byte[] content) : MemoryStream(content)
    {
        public int MaxReadSize { get; init; } = int.MaxValue;

        public int PositionChanges { get; private set; }

        public override long Position
        {
            get => base.Position;
            set
            {
                PositionChanges++;
                base.Position = value;
            }
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            base.Read(buffer, offset, Math.Min(count, MaxReadSize));
    }
}
