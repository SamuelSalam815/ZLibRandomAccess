using System;
using System.IO;
using System.IO.Compression;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Deflate;
using ZLibWrapper.Tests.Deflate;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(GZipCompressionStream))]
public class GZipCompressionStreamTest
{
    [TestMethod]
    public void InitializeThenClose()
    {
        var outputStream = new MemoryStream();
        using (new StreamWriter(
                   new GZipCompressionStream(outputStream, true)))
        {
        }
        outputStream.Seek(0, SeekOrigin.Begin);
        using (var reader = new StreamReader(
                   new GZipStream(outputStream, CompressionMode.Decompress)))
        {
            reader.ReadToEnd().ShouldBeEmpty();
        }
    }

    [TestMethod]
    public void WritingPastTheEndOfTheInputBuffer_ThrowsException()
    {
        var action = () =>
        {
            var outputStream = new MemoryStream();
            using var writer = new GZipCompressionStream(outputStream, true);
            writer.Write([], 1, 1);
        };

        action.ShouldThrow<ArgumentOutOfRangeException>();
    }

    [TestMethod]
    public void RoundTripTest()
    {
        const string expectedText = "Hello, World";

        var compressedText = new MemoryStream();
        using (var writer = new StreamWriter(
                   new GZipCompressionStream(compressedText, true)))
        {
            writer.Write(expectedText);
        }

        compressedText.Seek(0, SeekOrigin.Begin);
        string actualText;
        using (var reader = new StreamReader(
                   new GZipStream(compressedText, CompressionMode.Decompress)))
        {
            actualText = reader.ReadToEnd();
        }

        actualText.ShouldBe(expectedText);
    }
}
