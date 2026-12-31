using System.IO;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibBindings.Constants;
using ZLibWrapper.Deflate;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(GZipDeflater))]
public class GZipDeflaterTest
{
    private static readonly byte[] DefaultHeader =
        [0x1F, 0x8B, 0x08, 0, 0, 0, 0, 0, 0, 0x0A];

    [TestMethod]
    [DataRow(7, DisplayName = "header needs two buffers")]
    [DataRow(10, DisplayName = "header fills the buffer exactly")]
    [DataRow(1024, DisplayName = "header fits with space left")]
    public void WriteHeader_WritesOnlyTheHeader_ForAnyOutputBufferSize(
        int outputBufferSize)
    {
        using var output = new MemoryStream();
        using var deflater = new GZipDeflater(output, outputBufferSize);

        deflater.WriteHeader();

        output.ToArray().ShouldBe(DefaultHeader);
        deflater.CompressedBytesWritten.ShouldBe(DefaultHeader.Length);
        deflater.UncompressedBytesWritten.ShouldBe(0);
    }

    [TestMethod]
    public void Compress_ThrowsZLibException_WhenZLibReturnsBufferError()
    {
        using var output = new MemoryStream();
        using var deflater = new GZipDeflater(output, 1024);
        deflater.WriteHeader();

        Should.Throw<ZLibException>(
            () => deflater.Compress([], ZFlushValue.Z_NO_FLUSH));
    }
}
