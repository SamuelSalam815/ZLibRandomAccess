using System;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Deflate;
using ZLibWrapper.RandomAccess;
using ZLibWrapper.RandomAccess.FullFlush;

namespace ZLibWrapper.Tests.RandomAccess.FullFlush;

[TestClass]
[TestSubject(typeof(FullFlushAccessPointIndex))]
public class FullFlushAccessPointIndexTest
{
    private static readonly AccessPointOffset AfterHeader = new(0, 10);

    private static readonly AccessPointOffset First = new(100, 40);

    private static readonly AccessPointOffset Second = new(200, 90);

    private static readonly AccessPointOffset Third = new(300, 130);

    [TestMethod]
    [DataRow(200, DisplayName = "last point is at the end of the data")]
    [DataRow(250, DisplayName = "data continues after the last point")]
    public void Build_ReturnsIndexWithPointsAndLength(long uncompressedLength)
    {
        var index = CreateBuilder(AfterHeader, First, Second)
            .Build(uncompressedLength);

        index.ShouldBe([AfterHeader, First, Second]);
        index.UncompressedLength.ShouldBe(uncompressedLength);
    }

    [TestMethod]
    public void Build_ThrowsInvalidOperation_WhenThereAreNoPoints()
    {
        Should.Throw<InvalidOperationException>(() => CreateBuilder().Build(0));
    }

    [TestMethod]
    public void Build_ThrowsArgumentOutOfRange_WhenLengthIsBeforeLastPoint()
    {
        var builder = CreateBuilder(AfterHeader, First);

        Should.Throw<ArgumentOutOfRangeException>(() => builder.Build(99));
    }

    [TestMethod]
    public void Add_DoesNotChangeAnIndexThatWasAlreadyBuilt()
    {
        var builder = CreateBuilder(AfterHeader);
        var index = builder.Build(100);

        builder.Add(First);

        index.ShouldBe([AfterHeader]);
    }

    [TestMethod]
    [DataRow(1, 10, DisplayName = "uncompressed offset is after the start")]
    [DataRow(-1, 10, DisplayName = "uncompressed offset is negative")]
    [DataRow(0, -1, DisplayName = "compressed offset is negative")]
    public void Add_ThrowsArgumentOutOfRange_WhenFirstPointIsInvalid(
        long uncompressedOffset,
        long compressedOffset)
    {
        var builder = CreateBuilder();

        Should.Throw<ArgumentOutOfRangeException>(
            () => builder.Add(
                new AccessPointOffset(uncompressedOffset, compressedOffset)));
    }

    [TestMethod]
    [DataRow(100, 41, DisplayName = "uncompressed offset equals the last point")]
    [DataRow(101, 40, DisplayName = "compressed offset equals the last point")]
    [DataRow(99, 41, DisplayName = "uncompressed offset is before the last point")]
    [DataRow(101, 39, DisplayName = "compressed offset is before the last point")]
    public void Add_ThrowsArgumentOutOfRange_WhenAnOffsetDoesNotPassLastPoint(
        long uncompressedOffset,
        long compressedOffset)
    {
        var builder = CreateBuilder(AfterHeader, First);

        Should.Throw<ArgumentOutOfRangeException>(
            () => builder.Add(
                new AccessPointOffset(uncompressedOffset, compressedOffset)));
    }

    [TestMethod]
    [DataRow(0, 0, 10, DisplayName = "start of the data")]
    [DataRow(99, 0, 10, DisplayName = "just before the first point")]
    [DataRow(100, 100, 40, DisplayName = "exactly the first point")]
    [DataRow(199, 100, 40, DisplayName = "between the first and second")]
    [DataRow(200, 200, 90, DisplayName = "exactly the second point")]
    [DataRow(299, 200, 90, DisplayName = "between the second and third")]
    [DataRow(300, 300, 130, DisplayName = "exactly the last point")]
    [DataRow(long.MaxValue, 300, 130, DisplayName = "far past the last point")]
    public void FindAtOrBefore_ReturnsLatestPointAtOrBeforeOffset(
        long uncompressedOffset,
        long expectedUncompressed,
        long expectedCompressed)
    {
        var index = CreateBuilder(AfterHeader, First, Second, Third).Build(350);

        index.FindAtOrBefore(uncompressedOffset)
            .ShouldBe(new AccessPointOffset(expectedUncompressed, expectedCompressed));
    }

    [TestMethod]
    public void FindAtOrBefore_ThrowsArgumentOutOfRange_WhenOffsetIsNegative()
    {
        var index = CreateBuilder(AfterHeader).Build(0);

        Should.Throw<ArgumentOutOfRangeException>(() => index.FindAtOrBefore(-1));
    }

    private static FullFlushAccessPointIndex.Builder CreateBuilder(
        params AccessPointOffset[] points)
    {
        var builder = new FullFlushAccessPointIndex.Builder();
        foreach (var point in points)
        {
            builder.Add(point);
        }

        return builder;
    }
}
