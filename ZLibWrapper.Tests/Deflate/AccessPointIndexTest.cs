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
    private static readonly AccessPointOffset First = new(100, 40);

    private static readonly AccessPointOffset Second = new(200, 90);

    private static readonly AccessPointOffset Third = new(300, 130);

    [TestMethod]
    public void Constructor_ContainsOnlyStart()
    {
        var index = new AccessPointIndex();

        index.Count.ShouldBe(1);
        index[0].ShouldBe(AccessPointIndex.Start);
    }

    [TestMethod]
    public void Start_IsTheZeroOffset()
    {
        AccessPointIndex.Start.ShouldBe(new AccessPointOffset(0, 0));
    }

    [TestMethod]
    public void Add_AppendsAfterStart_WhenPointsIncrease()
    {
        var index = new AccessPointIndex();

        index.Add(First);
        index.Add(Second);

        index.Count.ShouldBe(3);
        index[1].ShouldBe(First);
        index[2].ShouldBe(Second);
    }

    [TestMethod]
    [DataRow(0, 1, DisplayName = "uncompressed offset equals start")]
    [DataRow(1, 0, DisplayName = "compressed offset equals start")]
    [DataRow(0, 0, DisplayName = "both offsets equal start")]
    public void Add_ThrowsArgumentOutOfRange_WhenAnOffsetDoesNotPassStart(
        long uncompressedOffset,
        long compressedOffset)
    {
        var index = new AccessPointIndex();

        Should.Throw<ArgumentOutOfRangeException>(
            () => index.Add(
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
        var index = new AccessPointIndex();
        index.Add(First);

        Should.Throw<ArgumentOutOfRangeException>(
            () => index.Add(
                new AccessPointOffset(uncompressedOffset, compressedOffset)));
    }

    [TestMethod]
    [DataRow(0, 0, 0, DisplayName = "start of file")]
    [DataRow(99, 0, 0, DisplayName = "just before the first point")]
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
        index.Add(First);
        index.Add(Second);
        index.Add(Third);

        index.FindAtOrBefore(uncompressedOffset)
            .ShouldBe(new AccessPointOffset(expectedUncompressed, expectedCompressed));
    }

    [TestMethod]
    public void FindAtOrBefore_ReturnsStart_WhenNoPointsWereAdded()
    {
        new AccessPointIndex().FindAtOrBefore(1000).ShouldBe(AccessPointIndex.Start);
    }

    [TestMethod]
    public void FindAtOrBefore_ThrowsArgumentOutOfRange_WhenOffsetIsNegative()
    {
        Should.Throw<ArgumentOutOfRangeException>(
            () => new AccessPointIndex().FindAtOrBefore(-1));
    }
}
