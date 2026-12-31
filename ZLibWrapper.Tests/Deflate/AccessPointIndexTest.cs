using System;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Deflate;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(AccessPointIndex))]
public class AccessPointIndexTest
{
    private static readonly AccessPointOffset AfterHeader = new(0, 10);

    private static readonly AccessPointOffset First = new(100, 40);

    private static readonly AccessPointOffset Second = new(200, 90);

    private static readonly AccessPointOffset Third = new(300, 130);

    [TestMethod]
    public void Constructor_CreatesEmptyIndex()
    {
        new AccessPointIndex().Count.ShouldBe(0);
    }

    [TestMethod]
    public void Add_AppendsPoints_WhenPointsIncrease()
    {
        var index = new AccessPointIndex();

        index.Add(AfterHeader);
        index.Add(First);
        index.Add(Second);

        index.Count.ShouldBe(3);
        index[0].ShouldBe(AfterHeader);
        index[1].ShouldBe(First);
        index[2].ShouldBe(Second);
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(-1)]
    public void Add_ThrowsArgumentOutOfRange_WhenFirstPointIsNotAtUncompressedStart(
        long uncompressedOffset)
    {
        var index = new AccessPointIndex();

        Should.Throw<ArgumentOutOfRangeException>(
            () => index.Add(new AccessPointOffset(uncompressedOffset, 10)));
        index.Count.ShouldBe(0);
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
        var index = new AccessPointIndex();
        index.Add(AfterHeader);
        index.Add(First);

        Should.Throw<ArgumentOutOfRangeException>(
            () => index.Add(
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
        var index = new AccessPointIndex();
        index.Add(AfterHeader);
        index.Add(First);
        index.Add(Second);
        index.Add(Third);

        index.FindAtOrBefore(uncompressedOffset)
            .ShouldBe(new AccessPointOffset(expectedUncompressed, expectedCompressed));
    }

    [TestMethod]
    public void FindAtOrBefore_ThrowsInvalidOperation_WhenIndexIsEmpty()
    {
        Should.Throw<InvalidOperationException>(
            () => new AccessPointIndex().FindAtOrBefore(1000));
    }

    [TestMethod]
    public void FindAtOrBefore_ThrowsArgumentOutOfRange_WhenOffsetIsNegative()
    {
        Should.Throw<ArgumentOutOfRangeException>(
            () => new AccessPointIndex().FindAtOrBefore(-1));
    }
}
