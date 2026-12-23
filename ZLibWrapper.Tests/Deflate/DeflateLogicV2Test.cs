using System;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibBindings.Constants;
using ZLibWrapper.Deflate;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(DeflateLogicV2))]
public class DeflateLogicV2Test
{

    [TestMethod]
    public void DefaultConstructedInstance_ShouldThrow()
    {
        Action action1 = () => new DeflateLogicV2().GetFlushValue();
        Action action2 = () => new DeflateLogicV2().ShouldContinue(NonFatalReturnCode.Z_OK, 0);
        action1.ShouldThrow<InvalidOperationException>();
        action2.ShouldThrow<InvalidOperationException>();
    }

    [TestMethod]
    [DataRow(DeflateRequestType.Write, ZFlushValue.Z_NO_FLUSH)]
    [DataRow(DeflateRequestType.Close, ZFlushValue.Z_FINISH)]
    public void RequestType_MapsToExpectedFlushValue(DeflateRequestType requestType, ZFlushValue expectedFlushValue)
    {
        new DeflateLogicV2(requestType).GetFlushValue().ShouldBe(expectedFlushValue);
    }

    [TestMethod]
    public void WhenInputIsEmptyAndWriting_ShouldNotContinue()
    {
        new DeflateLogicV2(DeflateRequestType.Write)
            .ShouldContinue(
                NonFatalReturnCode.Z_OK,
                0)
            .ShouldBeFalse();
    }

    [TestMethod]
    public void WhenInputIsNonEmptyAndWriting_ShouldContinue()
    {
        new DeflateLogicV2(DeflateRequestType.Write)
            .ShouldContinue(
                NonFatalReturnCode.Z_OK,
                3)
            .ShouldBeTrue();
    }

    [TestMethod]
    [DataRow(DeflateRequestType.Write, NonFatalReturnCode.Z_BUF_ERROR)]
    [DataRow(DeflateRequestType.Write, NonFatalReturnCode.Z_NEED_DICT)]
    [DataRow(DeflateRequestType.Write, NonFatalReturnCode.Z_STREAM_END)]
    [DataRow(DeflateRequestType.Close, NonFatalReturnCode.Z_BUF_ERROR)]
    [DataRow(DeflateRequestType.Close, NonFatalReturnCode.Z_NEED_DICT)]
    public void UnexpectedReturnCodes_ShouldThrow(DeflateRequestType requestType, NonFatalReturnCode returnCode)
    {
        Action action = () => new DeflateLogicV2(requestType)
            .ShouldContinue(
                returnCode,
                0);

        action.ShouldThrow<Exception>();
    }

    [TestMethod]
    public void WhenClosingOkReturnCode_ShouldContinue()
    {
        new DeflateLogicV2(DeflateRequestType.Close)
            .ShouldContinue(
                NonFatalReturnCode.Z_OK,
                0)
            .ShouldBeTrue();
    }

    [TestMethod]
    public void WhenClosingStreamEndReturnCode_ShouldNotContinue()
    {
        new DeflateLogicV2(DeflateRequestType.Close)
            .ShouldContinue(
                NonFatalReturnCode.Z_STREAM_END,
                0)
            .ShouldBeFalse();
    }

    [TestMethod]
    [DataRow(DeflateRequestType.Close)]
    [DataRow(DeflateRequestType.Write)]
    public void OnFirstCallShouldContinue_ShouldReturnTrue(DeflateRequestType requestType)
    {
        new DeflateLogicV2(requestType).ShouldContinue(null, 0).ShouldBeTrue();
    }
}
