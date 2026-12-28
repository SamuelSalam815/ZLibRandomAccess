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
        using var reader = new GZipDecompressionStream(new MemoryStream(Compress([])));

        reader.Read(new byte[4], 0, 4).ShouldBe(0);
    }

    [TestMethod]
    public void Read_ReturnsPayload_WhenInputArrivesInShortReads()
    {
        var expected = Enumerable.Range(0, 100_000).Select(index => (byte)(index * 31)).ToArray();
        using var input = new ShortReadStream(Compress(expected), 3);
        using var reader = new GZipDecompressionStream(input);
        using var output = new MemoryStream();
        var buffer = new byte[17];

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
        var expected = Enumerable.Range(0, 64).Select(index => (byte)(index * 17)).ToArray();
        using var reader = new GZipDecompressionStream(new MemoryStream(Compress(expected)));
        var buffer = new byte[80];
        var totalBytesRead = 0;

        while (totalBytesRead < expected.Length)
        {
            Array.Fill(buffer, (byte)0xCC);
            var bytesRead = reader.Read(buffer, 7, expected.Length);

            bytesRead.ShouldBeGreaterThan(0);
            buffer[..7].ShouldAllBe(value => value == 0xCC);
            buffer[7..(7 + bytesRead)].ShouldBe(expected[totalBytesRead..(totalBytesRead + bytesRead)]);
            buffer[(7 + bytesRead)..].ShouldAllBe(value => value == 0xCC);
            totalBytesRead += bytesRead;
        }
    }

    [TestMethod]
    public void Read_ReturnsFirstMemberOnly_WhenMembersAreConcatenated()
    {
        var first = "first member"u8.ToArray();
        var compressed = Compress(first).Concat(Compress(" and second member"u8.ToArray())).ToArray();
        using var reader = new GZipDecompressionStream(new MemoryStream(compressed));
        using var output = new MemoryStream();

        reader.CopyTo(output);

        output.ToArray().ShouldBe(first);
        reader.ReadByte().ShouldBe(-1);
        reader.ReadByte().ShouldBe(-1);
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
        var compressed = Compress("payload"u8.ToArray());
        using var reader = new GZipDecompressionStream(new MemoryStream(compressed[..^2]));

        Should.Throw<InvalidDataException>(() => reader.CopyTo(Stream.Null));
    }

    [TestMethod]
    public void Read_ThrowsZLibException_WhenTrailerIsCorrupt()
    {
        var compressed = Compress("payload"u8.ToArray());
        compressed[^1] ^= 0xff;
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
        using var reader = new GZipDecompressionStream(new MemoryStream(Compress(
            [.. "Hello, World!"u8])));
        reader.CopyTo(Stream.Null);
        reader.DeflateBlockBoundaryCount.ShouldBe(2);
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
