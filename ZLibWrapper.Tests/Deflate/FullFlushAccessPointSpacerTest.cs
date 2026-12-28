using System;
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
    [DataRow(0, DisplayName = "zero interval")]
    [DataRow(-1, DisplayName = "negative interval")]
    [DataRow(int.MinValue, DisplayName = "minimum interval")]
    public void Constructor_ThrowsArgumentOutOfRange_WhenIntervalIsNotPositive(int interval)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => new FullFlushAccessPointSpacer(interval));
    }

    [TestMethod]
    [DataRow(-1, 5, 0, DisplayName = "negative offset")]
    [DataRow(int.MinValue, 5, 0, DisplayName = "minimum offset")]
    [DataRow(0, -1, 0, DisplayName = "negative count")]
    [DataRow(0, int.MinValue, 0, DisplayName = "minimum count")]
    [DataRow(0, 5, -1, DisplayName = "negative bytes written since last access point")]
    [DataRow(0, 5, int.MinValue, DisplayName = "minimum bytes written since last access point")]
    public void DecidePumps_ThrowsArgumentOutOfRange_WhenAnyArgumentIsNegative(
        int offset,
        int count,
        int bytesWrittenSinceLastAccessPoint)
    {
        Should.Throw<ArgumentOutOfRangeException>(
            () => FullFlushAccessPointSpacer.DecidePumps(
                offset,
                count,
                bytesWrittenSinceLastAccessPoint,
                out _,
                out _));
    }

    [TestMethod]
    public void DecidePumps_DoesNotThrowArgumentOutOfRange_WhenAllArgumentsAreZero()
    {
        Should.NotThrow(() => FullFlushAccessPointSpacer.DecidePumps(0, 0, 0, out _, out _));
    }
}
