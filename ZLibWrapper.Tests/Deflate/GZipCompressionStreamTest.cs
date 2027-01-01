using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Deflate;
using ZLibWrapper.Inflate;
using ZLibWrapper.RandomAccess;
using ZLibWrapper.RandomAccess.FullFlush;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(GZipCompressionStream))]
public class GZipCompressionStreamTest
{
    [TestMethod]
    [DataRow("")]
    [DataRow("Hello, World")]
    public void Dispose_WritesDecompressibleGzipMember_WhenBytesWereWritten(string text)
    {
        var expected = Encoding.UTF8.GetBytes(text);

        var compressed = Compress(expected);

        Decompress(compressed).ShouldBe(expected);
    }

    [TestMethod]
    public void Dispose_WritesOutputReadableByGZipDecompressionStream_WhenBytesWereWritten()
    {
        var expected = "Hello, World"u8.ToArray();
        var compressed = Compress(expected);

        using var reader = new GZipDecompressionStream(compressed);
        using var output = new MemoryStream();
        reader.CopyTo(output);

        output.ToArray().ShouldBe(expected);
    }

    [TestMethod]
    // Runs in a subprocess because a mutant without the range check lets the
    // native deflate read outside the buffer and can kill the test host.
    [DataRow(0, 1, 1)]
    [DataRow(4, -1, 1)]
    [DataRow(4, 0, -1)]
    [DataRow(4, 3, 2)]
    public void Write_ThrowsArgumentOutOfRange_WhenRangeIsOutsideBuffer(
        int bufferLength,
        int offset,
        int count)
    {
        var crashTest = Path.Combine(AppContext.BaseDirectory, "ZLibWrapper.CrashTests.dll");
        using var process = Process.Start(
            new ProcessStartInfo(
                "dotnet",
                [
                    crashTest,
                    "Write_ThrowsArgumentOutOfRange_WhenRangeIsOutsideBuffer",
                    bufferLength.ToString(),
                    offset.ToString(),
                    count.ToString(),
                ])
            {
                RedirectStandardError = true,
            });
        process.ShouldNotBeNull();
        var standardError = process.StandardError.ReadToEnd();
        process.WaitForExit();
        process.ExitCode.ShouldBe(0, $"StandardError: {standardError}");
    }

    [TestMethod]
    public void Write_ProducesDecompressiblePayload_WhenWrittenInSmallChunks()
    {
        var expected = RandomBytes(100_000);

        Decompress(CompressInChunks(expected, null)).ShouldBe(expected);
    }

    [TestMethod]
    public void Write_ReadsOnlyWithinRequestedSegment_WhenOffsetIsNonZero()
    {
        const int payloadLength = 64;
        const int payloadByteStride = 17;
        const int bufferLength = 80;
        const int segmentOffset = 7;
        const byte untouchedByte = 0xCC;
        var expected = Enumerable.Range(0, payloadLength).Select(index => (byte)(index * payloadByteStride)).ToArray();
        var buffer = new byte[bufferLength];
        Array.Fill(buffer, untouchedByte);
        expected.CopyTo(buffer, segmentOffset);
        var compressed = new MemoryStream();

        using (var stream = new GZipCompressionStream(compressed, true))
        {
            stream.Write(buffer, segmentOffset, expected.Length);
        }

        compressed.Position = 0;
        Decompress(compressed).ShouldBe(expected);
    }

    [TestMethod]
    public void Write_PreservesLaterPayload_WhenCountIsZero()
    {
        var expected = "payload"u8.ToArray();
        var compressed = new MemoryStream();

        using (var stream = new GZipCompressionStream(compressed, true))
        {
            stream.Write(expected, 0, 0);
            stream.Write(expected, 0, expected.Length);
        }

        compressed.Position = 0;
        Decompress(compressed).ShouldBe(expected);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    public void Constructor_ThrowsArgumentOutOfRange_WhenIntervalIsNotPositive(
        int interval)
    {
        Should.Throw<ArgumentOutOfRangeException>(
            () => new GZipFullFlushAccessPointWritingStream(new MemoryStream(), true, interval));
    }

    [TestMethod]
    [DataRow(1, 100)]
    [DataRow(10, 25)]
    [DataRow(10, 10)]
    [DataRow(1000, 100_000)]
    public void Write_ProducesDecompressiblePayload_WhenIntervalIsSet(
        int interval,
        int payloadLength)
    {
        var expected = RandomBytes(payloadLength);

        Decompress(CompressInChunks(expected, interval)).ShouldBe(expected);
    }

    [TestMethod]
    public void Write_FullFlushesAtEveryInterval_WhenOneWriteSpansIntervals()
    {
        const int interval = 100;
        var payload = RandomBytes(2 * interval + 5);
        var compressed = new MemoryStream();

        using var stream = new GZipFullFlushAccessPointWritingStream(compressed, true, interval);
        stream.Write(payload, 0, payload.Length);

        CountFullFlushMarkers(compressed.ToArray()).ShouldBe(2);
    }

    [TestMethod]
    public void Write_FullFlushesWhenIntervalIsReached_AcrossWrites()
    {
        const int interval = 100;
        var payload = RandomBytes(interval);
        var compressed = new MemoryStream();

        using var stream = new GZipFullFlushAccessPointWritingStream(compressed, true, interval);
        stream.Write(payload, 0, 70);
        CountFullFlushMarkers(compressed.ToArray()).ShouldBe(0);

        stream.Write(payload, 70, 30);
        CountFullFlushMarkers(compressed.ToArray()).ShouldBe(1);
    }

    [TestMethod]
    public void Write_NeverFullFlushes_WhenIntervalIsNull()
    {
        var payload = RandomBytes(1000);
        var compressed = new MemoryStream();

        using var stream = new GZipCompressionStream(compressed, true);
        stream.Write(payload, 0, payload.Length);

        CountFullFlushMarkers(compressed.ToArray()).ShouldBe(0);
    }

    [TestMethod]
    [DataRow(100, 250)]
    [DataRow(5000, 12_000)]
    public void AccessPointCreated_ReportsOffsetsAfterHeaderAndEachFullFlush(
        int interval,
        int payloadLength)
    {
        var payload = RandomBytes(payloadLength);
        var compressed = new MemoryStream();
        var offsets = new List<AccessPointOffset>();
        var outputUpToEachAccessPoint = new List<byte[]>();

        using var stream =
            new GZipFullFlushAccessPointWritingStream(compressed, true, interval);
        stream.AccessPointCreated += (_, offset) =>
        {
            offsets.Add(offset);
            outputUpToEachAccessPoint.Add(compressed.ToArray());
        };
        stream.Write(payload, 0, payload.Length);

        var fullFlushCount = payloadLength / interval;
        var expectedUncompressedOffsets = Enumerable
            .Range(0, fullFlushCount + 1)
            .Select(accessPointNumber => (long)accessPointNumber * interval);
        var actualUncompressedOffsets = offsets
            .Select(offset => offset.OffsetInUncompressedStream);
        actualUncompressedOffsets.ShouldBe(expectedUncompressedOffsets);

        var expectedCompressedOffsets = outputUpToEachAccessPoint
            .Select(output => (long)output.Length);
        var actualCompressedOffsets = offsets
            .Select(offset => offset.OffsetInCompressedStream);
        actualCompressedOffsets.ShouldBe(expectedCompressedOffsets);

        outputUpToEachAccessPoint
            .Skip(1)
            .All(EndsWithFullFlushMarker)
            .ShouldBeTrue();
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1000)]
    public void AccessPointCreated_ReportsOnlyPointAfterHeader_WhenIntervalIsNull(
        int payloadLength)
    {
        var payload = RandomBytes(payloadLength);
        var compressed = new MemoryStream();
        var offsets = new List<AccessPointOffset>();

        using (var stream = new GZipFullFlushAccessPointWritingStream(compressed, true))
        {
            stream.AccessPointCreated += (_, offset) => offsets.Add(offset);
            if (payloadLength > 0)
            {
                stream.Write(payload, 0, payload.Length);
            }
        }

        var afterHeader = offsets.ShouldHaveSingleItem();
        afterHeader.OffsetInUncompressedStream.ShouldBe(0);
        compressed.Position = afterHeader.OffsetInCompressedStream;
        using var reader = new DeflateStream(compressed, CompressionMode.Decompress);
        using var actual = new MemoryStream();
        reader.CopyTo(actual);
        actual.ToArray().ShouldBe(payload);
    }

    [TestMethod]
    public void Dispose_WritesNothing_WhenHeaderWriteFailed()
    {
        var output = new FailingStream { IsFailing = true };
        var stream = new GZipCompressionStream(output, true);
        Should.Throw<IOException>(() => stream.Write([1], 0, 1));
        output.IsFailing = false;

        stream.Dispose();

        output.Length.ShouldBe(0);
    }

    [TestMethod]
    public void UncompressedBytesWritten_IsTotalLength_AfterDispose()
    {
        var stream = new GZipFullFlushAccessPointWritingStream(new MemoryStream(), false, 100);
        stream.Write(RandomBytes(250), 0, 250);

        stream.Dispose();

        stream.UncompressedBytesWritten.ShouldBe(250);
    }

    [TestMethod]
    public void Write_ThrowsArgumentNull_WhenBufferIsNull()
    {
        using var stream = new GZipCompressionStream(new MemoryStream(), true);

        Should.Throw<ArgumentNullException>(() => stream.Write(null!, 0, 0));
    }

    [TestMethod]
    public void Dispose_LeavesOutputOpen_WhenLeaveOpenIsTrue()
    {
        var output = new MemoryStream();
        var stream = new GZipCompressionStream(output, true);

        stream.Dispose();

        stream.CanWrite.ShouldBeFalse();
        output.CanWrite.ShouldBeTrue();
    }

    [TestMethod]
    public void Dispose_ClosesOutput_WhenLeaveOpenIsFalse()
    {
        var output = new MemoryStream();

        new GZipCompressionStream(output).Dispose();

        output.CanWrite.ShouldBeFalse();
    }

    [TestMethod]
    public void Dispose_DoesNotThrow_WhenCalledTwice()
    {
        var stream = new GZipCompressionStream(new MemoryStream(), true);
        stream.Dispose();

        Should.NotThrow(() => stream.Dispose());
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    public void Write_ThrowsObjectDisposed_WhenStreamIsDisposed(int count)
    {
        var stream = new GZipCompressionStream(new MemoryStream(), true);
        stream.Dispose();

        Should.Throw<ObjectDisposedException>(
            () => stream.Write(new byte[count], 0, count));
    }

    [TestMethod]
    public void Write_ThrowsObjectDisposed_WhenEventHandlerDisposesStream()
    {
        const int interval = 10;
        var payload = RandomBytes(2 * interval);
        var stream = new GZipFullFlushAccessPointWritingStream(new MemoryStream(), true, interval);
        stream.AccessPointCreated += (_, _) => stream.Dispose();

        Should.Throw<ObjectDisposedException>(
            () => stream.Write(payload, 0, payload.Length));
    }

    [TestMethod]
    public void Dispose_ReleasesStreamAndClosesOutput_WhenOutputWriteFails()
    {
        var output = new FailingStream { IsFailing = true };
        var stream = new GZipCompressionStream(output);

        Should.Throw<IOException>(() => stream.Dispose());

        stream.CanWrite.ShouldBeFalse();
        output.CanWrite.ShouldBeFalse();
    }

    private sealed class FailingStream : MemoryStream
    {
        public bool IsFailing { get; set; }

        public override void Write(byte[] buffer, int offset, int count)
        {
            if (IsFailing)
            {
                throw new IOException("The output stream failed");
            }

            base.Write(buffer, offset, count);
        }
    }

    [TestMethod]
    public void Write_ThrowsInvalidOperation_WhenOutputFailedEarlier()
    {
        const int interval = 100;
        var payload = RandomBytes(interval);
        var output = new FailingStream();
        var stream = new GZipFullFlushAccessPointWritingStream(output, true, interval);
        stream.Write(payload, 0, payload.Length);
        var lengthBeforeFailure = output.Length;

        output.IsFailing = true;
        Should.Throw<IOException>(() => stream.Write(payload, 0, payload.Length));
        output.IsFailing = false;

        Should.Throw<InvalidOperationException>(
            () => stream.Write(payload, 0, payload.Length));
        stream.Dispose();
        output.Length.ShouldBe(lengthBeforeFailure);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow(100)]
    public void Flush_DoesNotChangeCompressedOutput_BetweenWrites(int? interval)
    {
        var payload = RandomBytes(5000);

        CompressInTwoWrites(true).ShouldBe(CompressInTwoWrites(false));

        byte[] CompressInTwoWrites(bool flushBetweenWrites)
        {
            const int firstWriteLength = 2050;
            var compressed = new MemoryStream();
            using (var stream = new GZipFullFlushAccessPointWritingStream(compressed, true, interval))
            {
                stream.Write(payload, 0, firstWriteLength);
                if (flushBetweenWrites)
                {
                    stream.Flush();
                }

                stream.Write(payload, firstWriteLength, payload.Length - firstWriteLength);
            }

            return compressed.ToArray();
        }
    }

    [TestMethod]
    public void Flush_ThrowsObjectDisposed_WhenStreamIsDisposed()
    {
        var stream = new GZipCompressionStream(new MemoryStream(), true);
        stream.Dispose();

        Should.Throw<ObjectDisposedException>(() => stream.Flush());
    }

    [TestMethod]
    public void Position_ThrowsNotSupported_BecauseStreamCannotSeek()
    {
        using var stream = new GZipCompressionStream(new MemoryStream(), true);

        Should.Throw<NotSupportedException>(() => stream.Position);
        Should.Throw<NotSupportedException>(() => stream.Position = 1);
    }

    [TestMethod]
    [DataRow(-1)]
    [DataRow(0)]
    [DataRow(6)]
    public void Constructor_ThrowsArgumentOutOfRange_WhenOutputBufferIsTooSmall(
        int outputBufferSize)
    {
        Should.Throw<ArgumentOutOfRangeException>(
            () => new GZipCompressionStream(
                new MemoryStream(),
                true,
                outputBufferSize: outputBufferSize));
    }

    [TestMethod]
    [DataRow(7)]
    [DataRow(8)]
    // The default gzip header fills this buffer exactly.
    [DataRow(10)]
    [DataRow(100_000)]
    public void AccessPoints_DecompressFromTheirOffset_ForAnyOutputBufferSize(
        int outputBufferSize)
    {
        const int interval = 100;
        const int fullFlushCount = 20;
        var payload = RandomBytes(fullFlushCount * interval);
        var compressed = new MemoryStream();
        var offsets = new List<AccessPointOffset>();

        using (var stream = new GZipFullFlushAccessPointWritingStream(
                   compressed,
                   true,
                   interval,
                   outputBufferSize))
        {
            stream.AccessPointCreated += (_, offset) => offsets.Add(offset);
            stream.Write(payload, 0, payload.Length);
        }

        offsets.Count.ShouldBe(fullFlushCount + 1);
        foreach (var offset in offsets)
        {
            compressed.Position = offset.OffsetInCompressedStream;
            using var reader = new DeflateStream(compressed, CompressionMode.Decompress, true);
            using var actual = new MemoryStream();
            reader.CopyTo(actual);
            actual.ToArray().ShouldBe(payload[(int)offset.OffsetInUncompressedStream..]);
        }

        compressed.Position = 0;
        Decompress(compressed).ShouldBe(payload);
    }

    private static MemoryStream CompressInChunks(
        byte[] input,
        int? accessPointByteInterval)
    {
        const int chunkSize = 17;
        var compressed = new MemoryStream();
        using (var stream = new GZipFullFlushAccessPointWritingStream(
                   compressed,
                   true,
                   accessPointByteInterval))
        {
            for (var offset = 0; offset < input.Length; offset += chunkSize)
            {
                stream.Write(
                    input,
                    offset,
                    Math.Min(chunkSize, input.Length - offset));
            }
        }

        compressed.Position = 0;
        return compressed;
    }

    private static byte[] RandomBytes(int length)
    {
        const int randomSeed = 42;
        var bytes = new byte[length];
        new Random(randomSeed).NextBytes(bytes);
        return bytes;
    }

    // A full flush ends with an empty stored block: 00 00 FF FF.
    private static readonly byte[] FullFlushMarker = [0x00, 0x00, 0xFF, 0xFF];

    private static bool EndsWithFullFlushMarker(byte[] compressed)
    {
        return compressed.AsSpan().EndsWith(FullFlushMarker);
    }

    private static int CountFullFlushMarkers(byte[] compressed)
    {
        var marker = FullFlushMarker;
        var count = 0;
        for (var index = 0; index <= compressed.Length - marker.Length; index++)
        {
            if (compressed.AsSpan(index, marker.Length).SequenceEqual(marker))
            {
                count++;
                index += marker.Length - 1;
            }
        }

        return count;
    }

    private static MemoryStream Compress(byte[] input)
    {
        var compressed = new MemoryStream();
        using (var stream = new GZipCompressionStream(compressed, true))
        {
            stream.Write(input, 0, input.Length);
        }

        compressed.Position = 0;
        return compressed;
    }

    private static byte[] Decompress(MemoryStream compressed)
    {
        using var gzip = new GZipStream(compressed, CompressionMode.Decompress);
        using var output = new MemoryStream();
        gzip.CopyTo(output);
        return output.ToArray();
    }
}
