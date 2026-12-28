using System;
using System.Collections.Generic;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Deflate;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(FullFlushAccessPointSpacer))]
public class FullFlushAccessPointSpacerTest
{
    [TestMethod]
    [DataRow(0, 0, 1, DisplayName = "zero interval")]
    [DataRow(-1, 0, 1, DisplayName = "negative interval")]
    [DataRow(10, -1, 1, DisplayName = "negative bytes read")]
    [DataRow(10, 10, 1, DisplayName = "bytes read equals the interval")]
    [DataRow(10, 11, 1, DisplayName = "bytes read exceeds the interval")]
    [DataRow(10, 0, -1, DisplayName = "negative available bytes")]
    public void NextChunk_ThrowsArgumentOutOfRange_WhenArgumentIsOutOfRange(
        int interval,
        int bytesReadSinceAccessPoint,
        int bytesAvailable)
    {
        Should.Throw<ArgumentOutOfRangeException>(
            () => FullFlushAccessPointSpacer.NextChunk(
                interval,
                bytesReadSinceAccessPoint,
                bytesAvailable));
    }

    [TestMethod]
    [DataRow(10, 0, 4, 4, DeflateRequestType.Write, 4, DisplayName = "partway into an interval")]
    [DataRow(10, 4, 4, 4, DeflateRequestType.Write, 8, DisplayName = "continues an interval")]
    [DataRow(10, 8, 4, 2, DeflateRequestType.FullFlush, 0, DisplayName = "stops at the access point")]
    [DataRow(10, 0, 10, 10, DeflateRequestType.FullFlush, 0, DisplayName = "fills an interval exactly")]
    [DataRow(10, 9, 1, 1, DeflateRequestType.FullFlush, 0, DisplayName = "reads the last byte")]
    [DataRow(10, 0, 25, 10, DeflateRequestType.FullFlush, 0, DisplayName = "takes one interval of a long write")]
    [DataRow(10, 3, 0, 0, DeflateRequestType.Write, 3, DisplayName = "nothing available")]
    public void NextChunk_ReturnsChunkUpToNextAccessPoint(
        int interval,
        int bytesReadSinceAccessPoint,
        int bytesAvailable,
        int expectedByteCount,
        DeflateRequestType expectedRequestType,
        int expectedBytesReadSinceAccessPoint)
    {
        FullFlushAccessPointSpacer
            .NextChunk(interval, bytesReadSinceAccessPoint, bytesAvailable)
            .ShouldBe(new PumpChunk(
                expectedByteCount,
                expectedRequestType,
                expectedBytesReadSinceAccessPoint));
    }

    [TestMethod]
    [DataRow(25, 0, DisplayName = "takes everything available")]
    [DataRow(0, 0, DisplayName = "nothing available")]
    [DataRow(int.MaxValue, 0, DisplayName = "largest write")]
    [DataRow(25, 7, DisplayName = "ignores bytes read")]
    public void NextChunk_ReturnsAllBytesAsWrite_WhenIntervalIsNull(
        int bytesAvailable,
        int bytesReadSinceAccessPoint)
    {
        FullFlushAccessPointSpacer
            .NextChunk(null, bytesReadSinceAccessPoint, bytesAvailable)
            .ShouldBe(new PumpChunk(
                bytesAvailable,
                DeflateRequestType.Write,
                0));
    }

    [TestMethod]
    public void NextChunk_ThrowsArgumentOutOfRange_WhenIntervalIsNullAndAvailableBytesAreNegative()
    {
        Should.Throw<ArgumentOutOfRangeException>(
            () => FullFlushAccessPointSpacer.NextChunk(null, 0, -1));
    }

    [TestMethod]
    [Timeout(1000)]
    public void NextChunk_SplitsAtEveryAccessPoint_WhenBytesReadIsFedBack()
    {
        const int interval = 10;
        var chunks = new List<(int ByteCount, DeflateRequestType RequestType)>();
        var bytesReadSinceAccessPoint = 0;

        for (var remaining = 25; remaining > 0;)
        {
            var chunk = FullFlushAccessPointSpacer.NextChunk(
                interval,
                bytesReadSinceAccessPoint,
                remaining);
            bytesReadSinceAccessPoint = chunk.BytesReadSinceAccessPoint;
            chunks.Add((chunk.ByteCount, chunk.RequestType));
            remaining -= chunk.ByteCount;
        }

        chunks.ShouldBe(
        [
            (10, DeflateRequestType.FullFlush),
            (10, DeflateRequestType.FullFlush),
            (5, DeflateRequestType.Write),
        ]);
        bytesReadSinceAccessPoint.ShouldBe(5);
    }
}
