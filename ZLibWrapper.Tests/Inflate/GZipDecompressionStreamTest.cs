using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper;
using ZLibWrapper.Inflate;

namespace ZLibWrapper.Tests.Inflate;

[TestClass]
[TestSubject(typeof(GZipDecompressionStream))]
public class GZipDecompressionStreamTest
{

    [TestMethod]
    public void InitializeThenClose()
    {
        var outputStream = new MemoryStream();
        using (new GZipStream(outputStream, new ZLibCompressionOptions(),true))
        {
        }
        outputStream.Position = 0;
        using (var reader = new StreamReader(
                   new GZipDecompressionStream(outputStream)))
        {
            reader.ReadToEnd().ShouldBeEmpty();
        }
    }

    [TestMethod]
    public void ReadsLargePayloadWithSmallReads()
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
    public void ReadReturnsProducedByteCountAndOnlyWritesWithinRequestedSegment()
    {
        var expected = Enumerable.Range(0, 64).Select(index => (byte)(index * 17)).ToArray();
        using var input = new ShortReadStream(Compress(expected), 2);
        using var reader = new GZipDecompressionStream(input);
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

        reader.Read(buffer, 7, expected.Length).ShouldBe(0);
    }

    [TestMethod]
    public void ReadsOnlyFirstConcatenatedMember()
    {
        var expected = "first member"u8.ToArray();
        var compressed = Compress("first member"u8.ToArray()).Concat(Compress(" and second member"u8.ToArray())).ToArray();
        using var reader = new GZipDecompressionStream(new MemoryStream(compressed));
        using var output = new MemoryStream();

        reader.CopyTo(output);

        output.ToArray().ShouldBe(expected);
        reader.ReadByte().ShouldBe(-1);
        reader.ReadByte().ShouldBe(-1);
    }

    [TestMethod]
    public void ZeroLengthReadDoesNotConsumeInput()
    {
        var expected = "payload"u8.ToArray();
        using var reader = new GZipDecompressionStream(new MemoryStream(Compress(expected)));
        var buffer = new byte[expected.Length];

        reader.Read(buffer.AsSpan(0, 0)).ShouldBe(0);
        reader.Read(buffer).ShouldBe(expected.Length);
        buffer.ShouldBe(expected);
    }

    [TestMethod]
    public void ThrowsForTruncatedMember()
    {
        var compressed = Compress("payload"u8.ToArray());
        using var reader = new GZipDecompressionStream(new MemoryStream(compressed[..^2]));

        Should.Throw<InvalidDataException>(() => reader.CopyTo(Stream.Null));
    }

    [TestMethod]
    public void ThrowsForCorruptMember()
    {
        var compressed = Compress("payload"u8.ToArray());
        compressed[^1] ^= 0xff;
        using var reader = new GZipDecompressionStream(new MemoryStream(compressed));

        Should.Throw<ZLibException>(() => reader.CopyTo(Stream.Null));
    }

    [TestMethod]
    public void ValidatesReadArguments()
    {
        using var reader = new GZipDecompressionStream(new MemoryStream(Compress([])));
        var buffer = new byte[4];

        Should.Throw<ArgumentNullException>(() => reader.Read(null!, 0, 0));
        Should.Throw<ArgumentOutOfRangeException>(() => reader.Read(buffer, -1, 1));
        Should.Throw<ArgumentOutOfRangeException>(() => reader.Read(buffer, 0, -1));
        Should.Throw<ArgumentException>(() => reader.Read(buffer, 3, 2));
    }

    [TestMethod]
    public void HonorsLeaveOpenAndDisposesNativeStream()
    {
        var leaveOpenInput = new MemoryStream(Compress([]));
        var leaveOpenReader = new GZipDecompressionStream(leaveOpenInput, true);
        leaveOpenReader.Dispose();
        leaveOpenReader.Dispose();

        leaveOpenReader.CanRead.ShouldBeFalse();
        leaveOpenInput.CanRead.ShouldBeTrue();

        var ownedInput = new MemoryStream(Compress([]));
        new GZipDecompressionStream(ownedInput).Dispose();
        ownedInput.CanRead.ShouldBeFalse();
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
