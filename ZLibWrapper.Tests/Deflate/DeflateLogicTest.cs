using System;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Deflate;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(DeflateLogic))]
public class DeflateLogicTest
{

    [TestMethod]
    public void UninitializedState_DecidesToInitialize()
    {
        new DeflateLogic().Decide(null, new DeflateStreamView(0, 0)).Action.ShouldBe(DeflateLogicAction.Initialize);
    }

    [TestMethod]
    public void ProvidingNonNullReturnValueWhenUninitialized_ShouldThrow()
    {
        var action = () => (object) new DeflateLogic().Decide(
            NonFatalReturnCode.Z_OK,
            new DeflateStreamView());

        action.ShouldThrow<Exception>();
    }

    [TestMethod]
    public void DecidingWithoutOutputSpace_ShouldRequestMoreOutputSpace()
    {
        new DeflateLogic(DeflateLogicState.Decompressing)
            .Decide(NonFatalReturnCode.Z_OK, new DeflateStreamView())
            .Action
            .ShouldBe(DeflateLogicAction.MakeRoomInOutputBuffer);
    }

    [TestMethod]
    public void DecidingWithEnoughOutputSpace_ShouldRequestCallToDeflate()
    {
        new DeflateLogic(DeflateLogicState.Decompressing)
            .Decide(NonFatalReturnCode.Z_OK, new DeflateStreamView(1,1))
            .Action
            .ShouldBe(DeflateLogicAction.CallDeflate);
    }
}
