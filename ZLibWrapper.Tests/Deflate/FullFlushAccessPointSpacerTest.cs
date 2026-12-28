using System;
using System.Collections.Generic;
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

    public static IEnumerable<TestDataRow<AccessPointTestCase>>
        GetAccessPointTestCases()
    {
        // A write that crosses the interval is split into a FullFlush pump
        // that ends exactly on the interval, then a Write pump for the rest.
        yield return new TestDataRow<AccessPointTestCase>(
            new AccessPointTestCase(
                Offset: 0,
                Count: 10,
                BytesSinceLastAccessPoint: 0,
                AccessPointInterval: 5,
                ExpectedFirstPump: new PumpArguments(0, 5, DeflateRequestType.FullFlush),
                ExpectedSecondPump: new PumpArguments(5, 5, DeflateRequestType.Write)))
        {
            DisplayName = "write from the start of an interval crosses it",
        };
        yield return new TestDataRow<AccessPointTestCase>(
            new AccessPointTestCase(
                Offset: 10,
                Count: 4,
                BytesSinceLastAccessPoint: 18,
                AccessPointInterval: 20,
                ExpectedFirstPump: new PumpArguments(10, 2, DeflateRequestType.FullFlush),
                ExpectedSecondPump: new PumpArguments(12, 2, DeflateRequestType.Write)))
        {
            DisplayName = "write from mid interval crosses it at a non-zero offset",
        };
        yield return new TestDataRow<AccessPointTestCase>(
            new AccessPointTestCase(
                Offset: 0,
                Count: 21,
                BytesSinceLastAccessPoint: 0,
                AccessPointInterval: 20,
                ExpectedFirstPump: new PumpArguments(0, 20, DeflateRequestType.FullFlush),
                ExpectedSecondPump: new PumpArguments(20, 1, DeflateRequestType.Write)))
        {
            DisplayName = "write overshoots the interval by one byte",
        };
        yield return new TestDataRow<AccessPointTestCase>(
            new AccessPointTestCase(
                Offset: 3,
                Count: 1,
                BytesSinceLastAccessPoint: 20,
                AccessPointInterval: 20,
                ExpectedFirstPump: new PumpArguments(3, 0, DeflateRequestType.FullFlush),
                ExpectedSecondPump: new PumpArguments(3, 1, DeflateRequestType.Write)))
        {
            DisplayName = "interval already full flushes before any bytes",
        };
    }

    [TestMethod]
    [DataRow(0, 1, 21, 20, DisplayName = "one byte past the interval")]
    [DataRow(0, 0, 21, 20, DisplayName = "past the interval with empty write")]
    [DataRow(0, 10, 25, 20, DisplayName = "write after being well past the interval")]
    public void DecidePumps_ThrowsArgumentOutOfRange_WhenBytesSinceLastAccessPointExceedsInterval(
        int offset,
        int count,
        int bytesSinceLastAccessPoint,
        int accessPointInterval)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => CreateSut(accessPointInterval)
            .DecidePumps(
                offset,
                count,
                bytesSinceLastAccessPoint,
                out _,
                out _));
    }

    [TestMethod]
    [DataRow(
        0,
        1,
        int.MaxValue,
        int.MaxValue,
        DisplayName = "bytes written plus count overflows")]
    [DataRow(
        int.MaxValue,
        2,
        0,
        1,
        DisplayName = "second pump offset overflows")]
    public void DecidePumps_ThrowsOverflow_WhenArithmeticExceedsInt(
        int offset,
        int count,
        int bytesSinceLastAccessPoint,
        int accessPointInterval)
    {
        Should.Throw<OverflowException>(() => CreateSut(accessPointInterval)
            .DecidePumps(
                offset,
                count,
                bytesSinceLastAccessPoint,
                out _,
                out _));
    }

    [TestMethod]
    [DynamicData(nameof(GetAccessPointTestCases))]
    public void DecidePumps_ReturnsTrueAndSplitsWrite_WhenAccessPointIsRequired(
        AccessPointTestCase testCase)
    {
        CreateSut(testCase.AccessPointInterval)
            .DecidePumps(
                testCase.Offset,
                testCase.Count,
                testCase.BytesSinceLastAccessPoint,
                out var firstPump,
                out var secondPump)
            .ShouldBeTrue();
        firstPump.ShouldBe(testCase.ExpectedFirstPump);
        secondPump.ShouldBe(testCase.ExpectedSecondPump);
    }

    public record AccessPointTestCase(
        int Offset,
        int Count,
        int BytesSinceLastAccessPoint,
        int AccessPointInterval,
        PumpArguments ExpectedFirstPump,
        PumpArguments ExpectedSecondPump);
}
