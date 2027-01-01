using System;
using System.IO;
using System.Linq;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibBindings.Constants;
using ZLibWrapper.Deflate;
using ZLibWrapper.RandomAccess.FullFlush;
using ZLibWrapper.Inflate;

namespace ZLibWrapper.Tests.Inflate;

[TestClass]
[TestSubject(typeof(Inflater))]
public class InflaterTest
{
    private const int WindowSize = 32 * 1024;

    // Long enough for several deflate blocks and for a full window.
    private const int PayloadLength = 10 * WindowSize;

    private static readonly byte[] Payload = CreatePayload();

    private static readonly byte[] CompressedPayload = Compress(Payload);

    [TestMethod]
    public void TryInflateToNextBlockBoundary_StopsAfterHeader_WhenCalledFirst()
    {
        const int defaultHeaderLength = 10;
        using var inflater = CreateInflater();

        inflater.TryInflateToNextBlockBoundary().ShouldBeTrue();

        inflater.CompressedBytesConsumed.ShouldBe(defaultHeaderLength);
        inflater.UncompressedBytesProduced.ShouldBe(0);
        inflater.UnusedBitCount.ShouldBe(0);
        inflater.IsInFinalBlock.ShouldBeFalse();
        inflater.CopyWindow().ShouldBeEmpty();
    }

    [TestMethod]
    public void TryInflateToNextBlockBoundary_ReachesEndOfData_AfterFinalBlock()
    {
        using var inflater = CreateInflater();

        while (!inflater.IsInFinalBlock)
        {
            inflater.TryInflateToNextBlockBoundary().ShouldBeTrue();
        }

        inflater.UncompressedBytesProduced.ShouldBe(PayloadLength);
        inflater.TryInflateToNextBlockBoundary().ShouldBeFalse();
        inflater.CompressedBytesConsumed.ShouldBe(CompressedPayload.Length);
    }

    [TestMethod]
    public void CopyWindow_ReturnsLastOutput_AtEachBlockBoundary()
    {
        using var inflater = CreateInflater();
        var fullWindowCount = 0;

        while (inflater.TryInflateToNextBlockBoundary())
        {
            var windowEnd = (int)inflater.UncompressedBytesProduced;
            var windowStart = Math.Max(0, windowEnd - WindowSize);
            var window = inflater.CopyWindow();

            window.ShouldBe(Payload[windowStart..windowEnd]);
            fullWindowCount += window.Length == WindowSize ? 1 : 0;
        }

        fullWindowCount.ShouldBeGreaterThan(1);
    }

    private static Inflater CreateInflater() =>
        new(
            new MemoryStream(CompressedPayload),
            ZWindowBits.WindowSize32Kb | ZWindowBits.GZipStream);

    // Compression tests need data with sufficient repetition.
    private static byte[] CreatePayload()
    {
        const int randomSeed = 42;
        const int distinctByteValues = 4;
        var random = new Random(randomSeed);
        return Enumerable.Range(0, PayloadLength)
            .Select(_ => (byte)random.Next(distinctByteValues))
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
