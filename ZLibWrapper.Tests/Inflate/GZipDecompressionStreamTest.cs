using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Inflate;

namespace ZLibWrapper.Tests.Inflate;

[TestClass]
[TestSubject(typeof(GZipDecompressionStream))]
public class GZipDecompressionStreamTest
{
    [TestMethod]
    public void Read_ReturnsZero_WhenMemberIsEmpty()
    {
        const int emptyMemberReadSize = 4;
        using var reader = new GZipDecompressionStream(new MemoryStream(Compress([])));

        reader.Read(new byte[emptyMemberReadSize], 0, emptyMemberReadSize).ShouldBe(0);
    }

    [TestMethod]
    public void Read_ReturnsPayload_WhenInputArrivesInShortReads()
    {
        const int largePayloadLength = 100_000;
        const int largePayloadByteStride = 31;
        const int shortReadInputSize = 3;
        const int smallOutputBufferSize = 17;
        var expected = Enumerable.Range(0, largePayloadLength)
            .Select(index => (byte)(index * largePayloadByteStride))
            .ToArray();
        using var input = new ShortReadStream(Compress(expected), shortReadInputSize);
        using var reader = new GZipDecompressionStream(input);
        using var output = new MemoryStream();
        var buffer = new byte[smallOutputBufferSize];

        int bytesRead;
        while ((bytesRead = reader.Read(buffer, 0, buffer.Length)) > 0)
        {
            output.Write(buffer, 0, bytesRead);
        }

        output.ToArray().ShouldBe(expected);
    }

    [TestMethod]
    public void Read_WritesOnlyWithinRequestedSegment_WhenOffsetIsNonZero()
    {
        const int offsetPayloadLength = 64;
        const int offsetPayloadByteStride = 17;
        const int offsetBufferLength = 80;
        const int segmentOffset = 7;
        const byte untouchedByte = 0xCC;
        var expected = Enumerable.Range(0, offsetPayloadLength)
            .Select(index => (byte)(index * offsetPayloadByteStride))
            .ToArray();
        using var reader = new GZipDecompressionStream(new MemoryStream(Compress(expected)));
        var buffer = new byte[offsetBufferLength];
        var totalBytesRead = 0;

        while (totalBytesRead < expected.Length)
        {
            Array.Fill(buffer, untouchedByte);
            var bytesRead = reader.Read(buffer, segmentOffset, expected.Length);

            bytesRead.ShouldBeGreaterThan(0);
            buffer[..segmentOffset].ShouldAllBe(value => value == untouchedByte);
            buffer[segmentOffset..(segmentOffset + bytesRead)]
                .ShouldBe(expected[totalBytesRead..(totalBytesRead + bytesRead)]);
            buffer[(segmentOffset + bytesRead)..].ShouldAllBe(value => value == untouchedByte);
            totalBytesRead += bytesRead;
        }
    }

    [TestMethod]
    public void Read_ReturnsFirstMemberOnly_WhenMembersAreConcatenated()
    {
        const int endOfStream = -1;
        var first = "first member"u8.ToArray();
        var compressed = Compress(first).Concat(Compress(" and second member"u8.ToArray())).ToArray();
        using var reader = new GZipDecompressionStream(new MemoryStream(compressed));
        using var output = new MemoryStream();

        reader.CopyTo(output);

        output.ToArray().ShouldBe(first);
        reader.ReadByte().ShouldBe(endOfStream);
        reader.ReadByte().ShouldBe(endOfStream);
    }

    [TestMethod]
    public void Read_ReturnsZeroWithoutConsumingInput_WhenCountIsZero()
    {
        var expected = "payload"u8.ToArray();
        using var reader = new GZipDecompressionStream(new MemoryStream(Compress(expected)));
        var buffer = new byte[expected.Length];

        reader.Read(buffer.AsSpan(0, 0)).ShouldBe(0);
        reader.Read(buffer).ShouldBe(expected.Length);
        buffer.ShouldBe(expected);
    }

    [TestMethod]
    public void Read_ThrowsInvalidData_WhenMemberIsTruncated()
    {
        const int truncatedTrailerBytes = 2;
        var compressed = Compress("payload"u8.ToArray());
        using var reader = new GZipDecompressionStream(new MemoryStream(compressed[..^truncatedTrailerBytes]));

        Should.Throw<InvalidDataException>(() => reader.CopyTo(Stream.Null));
    }

    [TestMethod]
    public void Read_ThrowsZLibException_WhenTrailerIsCorrupt()
    {
        const byte trailerCorruptionMask = 0xff;
        var compressed = Compress("payload"u8.ToArray());
        compressed[^1] ^= trailerCorruptionMask;
        using var reader = new GZipDecompressionStream(new MemoryStream(compressed));

        Should.Throw<ZLibException>(() => reader.CopyTo(Stream.Null));
    }

    [TestMethod]
    public void Read_ThrowsArgumentNull_WhenBufferIsNull()
    {
        using var reader = new GZipDecompressionStream(new MemoryStream(Compress([])));

        Should.Throw<ArgumentNullException>(() => reader.Read(null!, 0, 0));
    }

    [TestMethod]
    // Runs in a subprocess because a mutant without the range check lets the
    // native inflate write outside the buffer and can kill the test host.
    [DataRow(0, 1, 1)]
    [DataRow(4, -1, 1)]
    [DataRow(4, 0, -1)]
    [DataRow(4, 3, 2)]
    public void Read_ThrowsArgumentOutOfRange_WhenRangeIsOutsideBuffer(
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
                    "Read_ThrowsArgumentOutOfRange_WhenRangeIsOutsideBuffer",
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
    public void Dispose_LeavesInputOpen_WhenLeaveOpenIsTrue()
    {
        var input = new MemoryStream(Compress([]));
        var reader = new GZipDecompressionStream(input, true);

        reader.Dispose();

        reader.CanRead.ShouldBeFalse();
        input.CanRead.ShouldBeTrue();
    }

    [TestMethod]
    public void Dispose_ClosesInput_WhenLeaveOpenIsFalse()
    {
        var input = new MemoryStream(Compress([]));

        new GZipDecompressionStream(input).Dispose();

        input.CanRead.ShouldBeFalse();
    }

    [TestMethod]
    public void Dispose_DoesNotThrow_WhenCalledTwice()
    {
        var reader = new GZipDecompressionStream(new MemoryStream(Compress([])));
        reader.Dispose();

        Should.NotThrow(() => reader.Dispose());
    }

    [TestMethod]
    public void DeflateBlockBoundaryCount_IsTheExpectedValue_AfterDecompressingData()
    {
        const int expectedBlockBoundaryCount = 2;
        using var reader = new GZipDecompressionStream(new MemoryStream(Compress(
            [.. "Hello, World!"u8])));
        reader.CopyTo(Stream.Null);
        reader.DeflateBlockBoundaryCount.ShouldBe(expectedBlockBoundaryCount);
    }

    private static byte[] Compress(byte[] input)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionMode.Compress, true))
        {
            gzip.Write(input);
        }

        return output.ToArray();
    }

    private sealed class ShortReadStream(byte[] content, int maxReadSize) : MemoryStream(content)
    {
        public override int Read(byte[] buffer, int offset, int count) =>
            base.Read(buffer, offset, Math.Min(count, maxReadSize));
    }
}
