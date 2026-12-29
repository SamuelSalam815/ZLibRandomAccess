using System;
using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibBindings.Constants;
using ZLibWrapper.Deflate;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(DeflateLogic))]
public class DeflateLogicTest
{

    [TestMethod]
    public void DefaultConstructedInstance_ShouldThrow()
    {
        Action action1 = () => new DeflateLogic().GetFlushValue();
        Action action2 = () => new DeflateLogic().ShouldContinue(NonFatalReturnCode.Z_OK, 0, 1);
        action1.ShouldThrow<InvalidOperationException>();
        action2.ShouldThrow<InvalidOperationException>();
    }

    public static IEnumerable<object[]> GetValidRequestTypes()
    {
        return Enum.GetValues<DeflateRequestType>()
            .Where(value => value is not DeflateRequestType.Uninitialized)
            .Select(value => new object[] { value });
    }

    [TestMethod]
    [DynamicData(nameof(GetValidRequestTypes))]
    public void GetFlushValue_Returns_ForAllValidRequestTypes(DeflateRequestType requestType)
    {
        var action = () =>
        {
            new DeflateLogic(requestType).GetFlushValue();
        };
        action.ShouldNotThrow();
    }

    [TestMethod]
    [DataRow(DeflateRequestType.Write)]
    [DataRow(DeflateRequestType.FullFlush)]
    public void WhenInputIsEmptyAndWriting_ShouldNotContinue(DeflateRequestType deflateRequestType)
    {
        new DeflateLogic(deflateRequestType)
            .ShouldContinue(
                NonFatalReturnCode.Z_OK,
                0,
                1)
            .ShouldBeFalse();
    }

    [TestMethod]
    [DataRow(DeflateRequestType.Write)]
    [DataRow(DeflateRequestType.FullFlush)]
    public void WhenInputIsNonEmptyAndWriting_ShouldContinue(DeflateRequestType deflateRequestType)
    {
        new DeflateLogic(deflateRequestType)
            .ShouldContinue(
                NonFatalReturnCode.Z_OK,
                3,
                1)
            .ShouldBeTrue();
    }

    [TestMethod]
    [DataRow(DeflateRequestType.Write)]
    [DataRow(DeflateRequestType.FullFlush)]
    public void WhenOutputBufferIsFullAndWriting_ShouldContinue(DeflateRequestType deflateRequestType)
    {
        new DeflateLogic(deflateRequestType)
            .ShouldContinue(
                NonFatalReturnCode.Z_OK,
                0,
                0)
            .ShouldBeTrue();
    }

    [TestMethod]
    [DataRow(DeflateRequestType.Write, NonFatalReturnCode.Z_BUF_ERROR)]
    [DataRow(DeflateRequestType.Write, NonFatalReturnCode.Z_NEED_DICT)]
    [DataRow(DeflateRequestType.Write, NonFatalReturnCode.Z_STREAM_END)]
    [DataRow(DeflateRequestType.Close, NonFatalReturnCode.Z_BUF_ERROR)]
    [DataRow(DeflateRequestType.Close, NonFatalReturnCode.Z_NEED_DICT)]
    [DataRow(DeflateRequestType.FullFlush, NonFatalReturnCode.Z_BUF_ERROR)]
    [DataRow(DeflateRequestType.FullFlush, NonFatalReturnCode.Z_NEED_DICT)]
    [DataRow(DeflateRequestType.FullFlush, NonFatalReturnCode.Z_STREAM_END)]
    public void UnexpectedReturnCodes_ShouldThrow(DeflateRequestType requestType, NonFatalReturnCode returnCode)
    {
        Action action = () => new DeflateLogic(requestType)
            .ShouldContinue(
                returnCode,
                0,
                1);

        action.ShouldThrow<Exception>();
    }

    [TestMethod]
    public void WhenClosingOkReturnCode_ShouldContinue()
    {
        new DeflateLogic(DeflateRequestType.Close)
            .ShouldContinue(
                NonFatalReturnCode.Z_OK,
                0,
                1)
            .ShouldBeTrue();
    }

    [TestMethod]
    public void WhenClosingStreamEndReturnCode_ShouldNotContinue()
    {
        new DeflateLogic(DeflateRequestType.Close)
            .ShouldContinue(
                NonFatalReturnCode.Z_STREAM_END,
                0,
                1)
            .ShouldBeFalse();
    }

    [TestMethod]
    [DataRow(DeflateRequestType.Close)]
    [DataRow(DeflateRequestType.Write)]
    [DataRow(DeflateRequestType.FullFlush)]
    public void OnFirstCallShouldContinue_ShouldReturnTrue(DeflateRequestType requestType)
    {
        new DeflateLogic(requestType).ShouldContinue(null, 0, 1).ShouldBeTrue();
    }
}
