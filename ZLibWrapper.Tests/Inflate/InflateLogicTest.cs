using System;
using System.IO;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibBindings.Constants;
using ZLibWrapper.Extensions;
using ZLibWrapper.Inflate;

namespace ZLibWrapper.Tests.Inflate;

[TestClass]
[TestSubject(typeof(InflateLogic))]
public class InflateLogicTest
{
    [TestMethod]
    public void ShouldContinue_ReturnsFalse_WhenOutputIsProduced()
    {
        new InflateLogic().ShouldContinue(
                false,
                NonFatalReturnCode.Z_OK,
                7,
                8,
                2)
            .ShouldBeFalse();
    }

    [TestMethod]
    public void ShouldContinue_ReturnsFalse_WhenMemberEndsWithoutOutput()
    {
        new InflateLogic().ShouldContinue(
                false,
                NonFatalReturnCode.Z_STREAM_END,
                0,
                0,
                0)
            .ShouldBeFalse();
    }

    [TestMethod]
    public void ShouldContinue_ReturnsTrue_WhenInputIsConsumed()
    {
        new InflateLogic().ShouldContinue(
                false,
                NonFatalReturnCode.Z_OK,
                0,
                8,
                0)
            .ShouldBeTrue();
    }

    [TestMethod]
    public void ShouldContinue_Throws_WhenInputEndsBeforeMemberCompletes()
    {
        Action action = () =>
        {
            new InflateLogic().ShouldContinue(
                true,
                NonFatalReturnCode.Z_OK,
                0,
                0,
                0);
        };

        action.ShouldThrow<InvalidDataException>()
            .Message.ShouldBe(
                "The gzip stream ended before the member was complete.");
    }

    [TestMethod]
    public void ShouldContinue_ReturnsFalse_WhenOutputIsProducedAtInputEnd()
    {
        new InflateLogic().ShouldContinue(
                true,
                NonFatalReturnCode.Z_OK,
                5,
                3,
                0)
            .ShouldBeFalse();
    }

    [TestMethod]
    public void ShouldContinue_Throws_WhenInflateMakesNoProgress()
    {
        Action action = () =>
        {
            new InflateLogic().ShouldContinue(
                false,
                NonFatalReturnCode.Z_OK,
                0,
                8,
                8);
        };

        action.ShouldThrow<InvalidDataException>()
            .Message.ShouldBe("The gzip stream could not make progress.");
    }

    [TestMethod]
    public void DidStreamEnd_ReturnsTrue_WhenReturnCodeIsEndOfStream()
    {
        new InflateLogic().DidStreamEnd(NonFatalReturnCode.Z_STREAM_END)
            .ShouldBeTrue();
    }

    [TestMethod]
    public void DidStreamEnd_ReturnsFalse_WhenReturnCodeIsNotEndOfStream()
    {
        new InflateLogic().DidStreamEnd(NonFatalReturnCode.Z_OK)
            .ShouldBeFalse();
    }

    [TestMethod]
    [DataRow(ZDataType.Z_END_OF_BLOCK, 1)]
    [DataRow(ZDataType.Z_TEXT, 0)]
    [DataRow((ZDataType)13 | ZDataType.Z_END_OF_BLOCK, 1)]
    public void GetBlockIncrement_ReturnsExpectedValue(
        ZDataType streamDataType,
        int expectedIncrement)
    {
        new InflateLogic()
            .GetBlockBoundaryIncrement(streamDataType)
            .ShouldBe(expectedIncrement);
    }
}
