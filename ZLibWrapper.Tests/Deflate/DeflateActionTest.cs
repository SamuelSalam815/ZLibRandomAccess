using System;
using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
using Microsoft.Testing.Platform.Extensions.TestFramework;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibBindings.Constants;
using ZLibWrapper.Deflate;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(DeflateAction))]
public class DeflateActionTest
{

    [TestMethod]
    public void TryGetDeflate_FailsWhenActionIsNotDeflate()
    {
        new DeflateAction().TryGetDeflate(out var flushValue).ShouldBeFalse();
        flushValue.ShouldBeNull();
    }

    [TestMethod]
    public void TryGetDeflate_SucceedsWhenActionIsDeflate()
    {
        var expected = ZFlushValue.Z_FINISH;
        DeflateAction
            .CallDeflate(expected)
            .TryGetDeflate(out var actual)
            .ShouldBeTrue();

        actual.ShouldBe(expected);
    }

    public static IEnumerable<object[]> DeflateActionsExceptCallDeflate()
    {
        return Enum
            .GetValues<BookKeepingAction>()
            .Select(x => new object[] { x });
    }

    [TestMethod]
    [DynamicData(nameof(DeflateActionsExceptCallDeflate))]
    public void PerformBookKeepingSucceed_WhenActionIsNotCallDeflate(BookKeepingAction kind)
    {
        var action = () => (object)DeflateAction.PerformBookKeeping(kind);
        action.ShouldNotThrow();
    }

    [TestMethod]
    public void TryGetBookKeepingSucceeds_WhenActionIsBookKeepingAction()
    {
        DeflateAction
            .PerformBookKeeping(BookKeepingAction.MakeRoomInInputBuffer)
            .TryGetBookKeeping(out var action)
            .ShouldBeTrue();
        action.ShouldBe(BookKeepingAction.MakeRoomInInputBuffer);
    }

    [TestMethod]
    public void TryGetBookKeepingFails_WhenActionIsCallDeflate()
    {
        DeflateAction.CallDeflate(ZFlushValue.Z_FINISH)
            .TryGetBookKeeping(out var action)
            .ShouldBeFalse();
        action.ShouldBeNull();
    }
}
