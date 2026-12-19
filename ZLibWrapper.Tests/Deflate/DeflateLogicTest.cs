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
    public void DecompressingWithoutInputSpace_ShouldRequestMoreOutputSpace()
    {
        new DeflateLogic(DeflateLogicState.Decompressing)
            .Decide(NonFatalReturnCode.Z_OK, new DeflateStreamView(0,1))
            .Action
            .ShouldBe(DeflateLogicAction.MakeRoomInInputBuffer);
    }

    [TestMethod]
    public void DecompressingWithoutOutputSpace_ShouldRequestMoreOutputSpace()
    {
        new DeflateLogic(DeflateLogicState.Decompressing)
            .Decide(NonFatalReturnCode.Z_OK, new DeflateStreamView())
            .Action
            .ShouldBe(DeflateLogicAction.MakeRoomInOutputBuffer);
    }

    [TestMethod]
    public void DecompressingWithEnoughOutputSpace_ShouldRequestCallToDeflate()
    {
        new DeflateLogic(DeflateLogicState.Decompressing)
            .Decide(NonFatalReturnCode.Z_OK, new DeflateStreamView(1,1))
            .Action
            .ShouldBe(DeflateLogicAction.CallDeflate);
    }

    public static IEnumerable<object[]> AllDeflateLogicStates()
    {
        return Enum.GetValues<DeflateLogicState>()
            .Select(v => new object[] { v });
    }

    [TestMethod]
    [DynamicData(nameof(AllDeflateLogicStates))]
    public void NeedDictionaryInAnyState_ThrowsException(DeflateLogicState state)
    {
        var action = () => (object) new DeflateLogic(state).Decide(NonFatalReturnCode.Z_NEED_DICT, new DeflateStreamView(1,1));
        action.ShouldThrow<NotSupportedException>();
    }
}
