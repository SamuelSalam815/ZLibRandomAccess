using System;
using System.IO;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Deflate;
using ZLibWrapper.RandomAccess.SlidingWindow;

namespace ZLibWrapper.Tests.RandomAccess.SlidingWindow;

[TestClass]
[TestSubject(typeof(GZipSlidingWindowAccessPointBuilder))]
public class GZipSlidingWindowAccessPointBuilderTest
{
    private const int Interval = 20_000;

    [TestMethod]
    public void Build_ReturnsIndexWithPointAfterHeaderAndSpacedPoints()
    {
        var payload = new byte[300_000];
        new Random(1).NextBytes(payload);
        var compressed = Compress(payload);

        var index = new GZipSlidingWindowAccessPointBuilder(
            Interval,
            new MemoryStream(compressed)).Build();

        index.UncompressedLength.ShouldBe(payload.Length);
        index[0].OffsetInUncompressedStream.ShouldBe(0);
        index[0].Window.ShouldBeEmpty();
        index.Count.ShouldBeGreaterThan(1);
        for (var i = 1; i < index.Count; i++)
        {
            (index[i].OffsetInUncompressedStream - index[i - 1].OffsetInUncompressedStream)
                .ShouldBeGreaterThanOrEqualTo(Interval);
            index[i].Window.Length.ShouldBeLessThanOrEqualTo(32 * 1024);
        }
    }

    [TestMethod]
    public void Build_ThrowsInvalidData_WhenDataIsTruncated()
    {
        var compressed = Compress(new byte[100_000]);
        var truncated = compressed[..(compressed.Length / 2)];

        Should.Throw<InvalidDataException>(
            () => new GZipSlidingWindowAccessPointBuilder(
                Interval,
                new MemoryStream(truncated)).Build());
    }

    private static byte[] Compress(byte[] payload)
    {
        var output = new MemoryStream();
        using (var stream = new GZipCompressionStream(output, true))
        {
            stream.Write(payload, 0, payload.Length);
        }

        return output.ToArray();
    }
}
