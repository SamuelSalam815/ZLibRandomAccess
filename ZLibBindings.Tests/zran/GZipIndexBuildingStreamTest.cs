using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.zran;

namespace ZLibBindings.Tests.zran;

[TestClass]
[TestSubject(typeof(GZipIndexBuildingStream))]
public class GZipIndexBuildingStreamTest
{
    [MustDisposeResource]
    private GZipIndexBuildingStream RoundTripAscendingNumbers(
        byte firstNumber,
        int count,
        int snapshotInterval = 100)
    {
        ((int)firstNumber).ShouldBeGreaterThanOrEqualTo(0);
        count.ShouldBeGreaterThanOrEqualTo(0);
        var inputBytes =
            Enumerable.Range(firstNumber, count).Select(x => (byte)x).ToArray();
        var inputCount = inputBytes.Length;

        var inputStream = new MemoryStream();
        using (var dotnetGzipStream = new GZipStream(
                   inputStream,
                   CompressionLevel.Optimal,
                   leaveOpen: true))
        {
            dotnetGzipStream.Write(inputBytes);
        }
        inputStream.Position = 0;

        var systemUnderTest = new GZipIndexBuildingStream(inputStream, snapshotInterval);
        var output = new byte[inputCount];
        systemUnderTest.ReadExactly(output);
        output.ShouldBe(inputBytes);

        return systemUnderTest;
    }

    [TestMethod]
    public void PassingBytesThroughStream_DoesNotChangeThem()
    {
        using var sut = RoundTripAscendingNumbers(0, 256);
        sut.ReadByte().ShouldBe(-1);
    }

    [TestMethod]
    public void NumberOfSnapshotsMade_Is_Expected()
    {
        using var sut = RoundTripAscendingNumbers(0, 256, 32);
        sut.SnapshotsInvoked.Select(snapshot => snapshot.OffsetInUncompressedStream).ShouldBe([32, 64, 96, 128, 160, 192, 224, 256]);
    }
}
