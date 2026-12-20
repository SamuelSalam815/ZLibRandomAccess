using System;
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
    public void PerformBookKeepingWithDeflateKind_Throws()
    {
        var action = () =>
            (object)DeflateAction.PerformBookKeeping(
                DeflateActionKind.CallDeflate);
        action.ShouldThrow<Exception>();
    }

    [TestMethod]
    public void PerformBookKeepingWithNonDeflateKind_Succeeds()
    {
        DeflateAction.PerformBookKeeping(DeflateActionKind.Initialize);
    }
}
