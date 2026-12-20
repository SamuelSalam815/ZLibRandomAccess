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
    public void CanRetrieveFlushValue_WhenCreatingCallDeflateAction()
    {
        var expected = ZFlushValue.Z_FINISH;
        DeflateAction
            .CallDeflate(expected)
            .TryGetDeflate(out var actual)
            .ShouldBeTrue();

        actual.ShouldBe(expected);
    }
}
