using System;
using System.Collections.Generic;
using System.Linq;
using JetBrains.Annotations;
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
        new DeflateAction().TryGetDeflate(out _).ShouldBeFalse();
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

    [TestMethod]
    public void PerformBookKeepingThrows_WhenActionIsCallDeflate()
    {
        var action = () =>
            (object)DeflateAction.PerformBookKeeping(
                DeflateActionKind.CallDeflate);
        action.ShouldThrow<Exception>();
    }

    public static IEnumerable<object[]> DeflateActionsExceptCallDeflate()
    {
        return Enum
            .GetValues<DeflateActionKind>()
            .Except([DeflateActionKind.CallDeflate])
            .Select(x => new object[] { x });
    }

    [TestMethod]
    [DynamicData(nameof(DeflateActionsExceptCallDeflate))]
    public void PerformBookKeepingSucceed_WhenActionIsNotCallDeflate(DeflateActionKind kind)
    {
        var action = () => (object)DeflateAction.PerformBookKeeping(kind);
        action.ShouldNotThrow();
    }
}
