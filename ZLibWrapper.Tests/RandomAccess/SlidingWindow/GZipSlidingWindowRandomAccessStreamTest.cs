using System;
using System.IO;
using System.Linq;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Deflate;
using ZLibWrapper.RandomAccess.SlidingWindow;

namespace ZLibWrapper.Tests.RandomAccess.SlidingWindow;

[TestClass]
[TestSubject(typeof(GZipSlidingWindowRandomAccessStream))]
public class GZipSlidingWindowRandomAccessStreamTest
{
    private const int Interval = 20_000;

    private static readonly byte[] Payload = CreatePayload(300_000);

    private static readonly byte[] CompressedPayload = Compress(Payload);

    private static readonly SlidingWindowAccessPointIndex PayloadIndex =
        new GZipSlidingWindowAccessPointBuilder(
            Interval,
            new MemoryStream(CompressedPayload)).Build();

    [TestMethod]
    public void Index_HasPointsThatNeedAPartialByteAndAWindow()
    {
        PayloadIndex.Count.ShouldBeGreaterThan(3);
        PayloadIndex.Any(point => point.PreviousBlockBitsUsed > 0).ShouldBeTrue();
        PayloadIndex.Any(point => point.Window.Length > 0).ShouldBeTrue();
    }

    [TestMethod]
    public void Read_ReturnsPayloadFromEveryAccessPointAndBetween()
    {
        using var reader = CreateReader();
        var targets = PayloadIndex
            .SelectMany(point => new[]
            {
                point.OffsetInUncompressedStream,
                point.OffsetInUncompressedStream + 1,
                point.OffsetInUncompressedStream + 777,
            })
            .Where(target => target < Payload.Length);

        foreach (var target in targets)
        {
            reader.Position = target;
            var buffer = new byte[500];
            var bytesRead = reader.Read(buffer, 0, buffer.Length);

            buffer[..bytesRead].ShouldBe(Payload[(int)target..(int)(target + bytesRead)]);
            bytesRead.ShouldBeGreaterThan(0);
        }
    }

    [TestMethod]
    public void Read_ReturnsWholePayload_WhenReadFromStart()
    {
        using var reader = CreateReader();
        var output = new MemoryStream();

        reader.CopyTo(output);

        output.ToArray().ShouldBe(Payload);
    }

    [TestMethod]
    public void Length_IsUncompressedLength()
    {
        using var reader = CreateReader();

        reader.Length.ShouldBe(Payload.Length);
    }

    private static GZipSlidingWindowRandomAccessStream CreateReader() =>
        new(new MemoryStream(CompressedPayload), PayloadIndex);

    // Few different byte values make data that deflate compresses with matches,
    // and the repeating pattern makes matches reach back across block boundaries.
    private static byte[] CreatePayload(int length)
    {
        var random = new Random(7);
        var words = Enumerable.Range(0, 64)
            .Select(_ => (byte)('a' + random.Next(6)))
            .ToArray();
        return Enumerable.Range(0, length)
            .Select(i => words[(i * 31 + random.Next(3)) % words.Length])
            .ToArray();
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
