using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Deflate;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(DeflateAction))]
public class DeflateActionTest
{

    [TestMethod]
    public void TryGetDeflate_FailsWhenActionIsNotDeflate()
    {
        new DeflateAction().TryGetDeflate().ShouldBeFalse();
    }
}
