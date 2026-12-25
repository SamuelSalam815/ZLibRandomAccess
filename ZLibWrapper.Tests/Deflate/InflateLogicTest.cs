using System;
using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Deflate;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(InflateLogic))]
public class InflateLogicTest
{

    public static IEnumerable<object[]> AllNonFatalReturnCodes()
    {
        return
            Enum.GetValues<NonFatalReturnCode>()
                .Select(value => new object[] { value });
    }

    [TestMethod]
    [DataRow(null)]
    [DynamicData(nameof(AllNonFatalReturnCodes))]
    public void ShouldContinueReturnsFalse_WhenThereIsNoMoreOutputSpace(NonFatalReturnCode? returnCode)
    {
        new InflateLogic().ShouldContinue(returnCode, 0).ShouldBeFalse();
    }

    [TestMethod]
    public void ShouldContinueReturnsTrue_WhenReturnCodeIsOk()
    {
        new InflateLogic().ShouldContinue(NonFatalReturnCode.Z_OK, 1)
            .ShouldBeTrue();
    }

    [TestMethod]
    public void ShouldContinueReturnsFalse_WhenReturnCodeIsEndOfStream()
    {
        new InflateLogic().ShouldContinue(NonFatalReturnCode.Z_STREAM_END, 1)
            .ShouldBeFalse();
    }

    [TestMethod]
    [DataRow(NonFatalReturnCode.Z_NEED_DICT)]
    [DataRow(NonFatalReturnCode.Z_BUF_ERROR)]
    public void ShouldContinueThrows_WhenReturnCodeIsNotSupported(NonFatalReturnCode returnCode)
    {
        var action = () =>
        {
            new InflateLogic().ShouldContinue(returnCode, 1);
        };

        action.ShouldThrow<Exception>();
    }

    [TestMethod]
    public void DidStreamEndReturnsTrue_WhenReturnCodeIsEndOfStream()
    {
        new InflateLogic().DidStreamEnd(NonFatalReturnCode.Z_STREAM_END)
            .ShouldBeTrue();
    }

    [TestMethod]
    [DataRow(NonFatalReturnCode.Z_NEED_DICT)]
    [DataRow(NonFatalReturnCode.Z_OK)]
    [DataRow(NonFatalReturnCode.Z_BUF_ERROR)]
    public void DidStreamEndReturnsFalse_WhenReturnCodeIsNotEndOfStream(NonFatalReturnCode returnCode)
    {
        new InflateLogic().DidStreamEnd(returnCode)
            .ShouldBeFalse();
    }

}
