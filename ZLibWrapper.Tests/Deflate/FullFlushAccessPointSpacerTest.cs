using System;
using System.Linq;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Deflate;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(FullFlushAccessPointSpacer))]
public class FullFlushAccessPointSpacerTest
{
    private FullFlushAccessPointSpacer CreateSut(int interval = 1) =>
        new(interval);

    [TestMethod]
    [DataRow(0, DisplayName = "zero interval")]
    [DataRow(-1, DisplayName = "negative interval")]
    [DataRow(int.MinValue, DisplayName = "minimum interval")]
    public void Constructor_ThrowsArgumentOutOfRange_WhenIntervalIsNotPositive(
        int interval)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => CreateSut(interval));
    }

    [TestMethod]
    [DataRow(-1, 5, 0, DisplayName = "negative offset")]
    [DataRow(int.MinValue, 5, 0, DisplayName = "minimum offset")]
    [DataRow(0, -1, 0, DisplayName = "negative count")]
    [DataRow(0, int.MinValue, 0, DisplayName = "minimum count")]
    [DataRow(
        0,
        5,
        -1,
        DisplayName = "negative bytes written since last access point")]
    [DataRow(
        0,
        5,
        int.MinValue,
        DisplayName = "minimum bytes written since last access point")]
    public void DecidePumps_ThrowsArgumentOutOfRange_WhenAnyArgumentIsNegative(
        int offset,
        int count,
        int bytesWrittenSinceLastAccessPoint)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => CreateSut()
            .DecidePumps(
                offset,
                count,
                bytesWrittenSinceLastAccessPoint,
                out _,
                out _));
    }

    [TestMethod]
    public void
        DecidePumps_DoesNotThrowArgumentOutOfRange_WhenAllArgumentsAreZero()
    {
        Should.NotThrow(() => CreateSut().DecidePumps(0, 0, 0, out _, out _));
    }

    [TestMethod]
    [DataRow(0, 1, 2, 3)]
    [DataRow(10, 1, 2, 3)]
    [DataRow(10, 1, 18, 20)]
    [DataRow(10, 0, 20, 20)]
    public void DecidePumps_ReturnsFalse_WhenAccessPointIsNotRequired(
        int offset,
        int count,
        int bytesSinceLastAccessPoint,
        int accessPointInterval)
    {
        CreateSut(accessPointInterval)
            .DecidePumps(offset, count, bytesSinceLastAccessPoint, out var firstPump, out var secondPump)
            .ShouldBeFalse();
        firstPump.ShouldBe(new PumpArguments(offset, count, DeflateRequestType.Write));
        secondPump.ShouldBeNull();
    }
}
