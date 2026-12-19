using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Deflate;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(DeflateLogic))]
public class DeflateLogicTest
{

    [TestMethod]
    public void UninitializedState_DecidesToInitialize()
    {
        new DeflateLogic().Decide(new DeflateState(null, 0, 0)).Action.ShouldBe(DeflateLogicAction.Initialize);
    }
}
