using System;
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
    public void Write_ThrowsArgumentOutOfRange_WhenCountExceedsBuffer()
    {
        var crashTest = Path.Combine(AppContext.BaseDirectory, "ZLibWrapper.CrashTests.dll");
        using var process = Process.Start(
            new ProcessStartInfo(
                "dotnet",
                [crashTest, "Write_ThrowsArgumentOutOfRange_WhenCountExceedsBuffer"])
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
        var expected = new byte[100_000];
        new Random(42).NextBytes(expected);
        var compressed = new MemoryStream();

        using (var stream = new GZipCompressionStream(compressed, true))
        {
            for (var offset = 0; offset < expected.Length; offset += 17)
            {
                stream.Write(expected, offset, Math.Min(17, expected.Length - offset));
            }
        }

        compressed.Position = 0;
        Decompress(compressed).ShouldBe(expected);
    }

    [TestMethod]
    public void Write_ReadsOnlyWithinRequestedSegment_WhenOffsetIsNonZero()
    {
        var expected = Enumerable.Range(0, 64).Select(index => (byte)(index * 17)).ToArray();
        var buffer = new byte[80];
        Array.Fill(buffer, (byte)0xCC);
        expected.CopyTo(buffer, 7);
        var compressed = new MemoryStream();

        using (var stream = new GZipCompressionStream(compressed, true))
        {
            stream.Write(buffer, 7, expected.Length);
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
    public void Write_ThrowsArgumentNull_WhenBufferIsNull()
    {
        using var stream = new GZipCompressionStream(new MemoryStream(), true);

        Should.Throw<ArgumentNullException>(() => stream.Write(null!, 0, 0));
    }

    [TestMethod]
    [DataRow(-1, 1)]
    [DataRow(0, -1)]
    public void Write_ThrowsArgumentOutOfRange_WhenOffsetOrCountIsNegative(int offset, int count)
    {
        using var stream = new GZipCompressionStream(new MemoryStream(), true);

        Should.Throw<ArgumentOutOfRangeException>(() => stream.Write(new byte[4], offset, count));
    }

    [TestMethod]
    public void Write_ThrowsArgumentException_WhenRangeExceedsBuffer()
    {
        using var stream = new GZipCompressionStream(new MemoryStream(), true);

        Should.Throw<ArgumentException>(() => stream.Write(new byte[4], 3, 2));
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
