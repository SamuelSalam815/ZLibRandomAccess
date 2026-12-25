using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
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
