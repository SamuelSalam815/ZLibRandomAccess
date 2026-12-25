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
    public void InflateShouldEnd_WhenThereIsNoMoreOutputSpace(NonFatalReturnCode? returnCode)
    {
        new InflateLogic().ShouldContinue(returnCode, 0).ShouldBeFalse();
    }

    [TestMethod]
    public void InflateShouldContinue_WhenReturnCodeIsOk()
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
    public void ShouldContinue_ThrowsWhenReturnCodeIsNotSupported(NonFatalReturnCode returnCode)
    {
        var action = () =>
        {
            new InflateLogic().ShouldContinue(returnCode, 1);
        };

        action.ShouldThrow<Exception>();
    }
}
