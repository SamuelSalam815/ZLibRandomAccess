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
    [DataRow(10, 0, -1, DisplayName = "negative pending bytes")]
    public void DecideNextChunk_ThrowsArgumentOutOfRange_WhenArgumentIsOutOfRange(
        int interval,
        int bytesReadSinceAccessPoint,
        int bytesPending)
    {
        Should.Throw<ArgumentOutOfRangeException>(
            () => FullFlushAccessPointSpacer.DecideNextChunk(
                interval,
                bytesReadSinceAccessPoint,
                bytesPending));
    }

    [TestMethod]
    [DataRow(10, 0, 4, 4, DeflateRequestType.Write, 4, DisplayName = "partway into an interval")]
    [DataRow(10, 4, 4, 4, DeflateRequestType.Write, 8, DisplayName = "continues an interval")]
    [DataRow(10, 8, 4, 2, DeflateRequestType.FullFlush, 0, DisplayName = "stops at the access point")]
    [DataRow(10, 0, 10, 10, DeflateRequestType.FullFlush, 0, DisplayName = "fills an interval exactly")]
    [DataRow(10, 9, 1, 1, DeflateRequestType.FullFlush, 0, DisplayName = "reads the last byte")]
    [DataRow(10, 0, 25, 10, DeflateRequestType.FullFlush, 0, DisplayName = "takes one interval of a long write")]
    [DataRow(10, 3, 0, 0, DeflateRequestType.Write, 3, DisplayName = "nothing pending")]
    public void DecideNextChunk_ReturnsChunkUpToNextAccessPoint(
        int interval,
        int bytesReadSinceAccessPoint,
        int bytesPending,
        int expectedByteCount,
        DeflateRequestType expectedRequestType,
        int expectedBytesReadSinceAccessPoint)
    {
        FullFlushAccessPointSpacer
            .DecideNextChunk(interval, bytesReadSinceAccessPoint, bytesPending)
            .ShouldBe(new PumpChunk(
                expectedByteCount,
                expectedRequestType,
                expectedBytesReadSinceAccessPoint));
    }

    [TestMethod]
    [DataRow(25, 0, DisplayName = "takes everything pending")]
    [DataRow(0, 0, DisplayName = "nothing pending")]
    [DataRow(int.MaxValue, 0, DisplayName = "largest write")]
    [DataRow(25, 7, DisplayName = "ignores bytes read")]
    public void DecideNextChunk_ReturnsAllBytesAsWrite_WhenIntervalIsNull(
        int bytesPending,
        int bytesReadSinceAccessPoint)
    {
        FullFlushAccessPointSpacer
            .DecideNextChunk(null, bytesReadSinceAccessPoint, bytesPending)
            .ShouldBe(new PumpChunk(
                bytesPending,
                DeflateRequestType.Write,
                0));
    }

    [TestMethod]
    public void DecideNextChunk_ThrowsArgumentOutOfRange_WhenIntervalIsNullAndPendingBytesAreNegative()
    {
        Should.Throw<ArgumentOutOfRangeException>(
            () => FullFlushAccessPointSpacer.DecideNextChunk(null, 0, -1));
    }

    [TestMethod]
    [DataRow(DeflateRequestType.FullFlush, true)]
    [DataRow(DeflateRequestType.Write, false)]
    public void TerminatesAccessPoint_MatchesRequestType(
        DeflateRequestType requestType,
        bool expected)
    {
        new PumpChunk(1, requestType, 0).TerminatesAccessPoint.ShouldBe(expected);
    }

    [TestMethod]
    [Timeout(1000)]
    public void DecideNextChunk_SplitsAtEveryAccessPoint_WhenBytesReadIsFedBack()
    {
        const int interval = 10;
        var chunks = new List<(int ByteCount, DeflateRequestType RequestType)>();
        var bytesReadSinceAccessPoint = 0;

        for (var remaining = 25; remaining > 0;)
        {
            var chunk = FullFlushAccessPointSpacer.DecideNextChunk(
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
