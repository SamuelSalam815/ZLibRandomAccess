using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibBindings.Constants;
using ZLibWrapper.Deflate;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(DeflateLogic))]
public class DeflateLogicTest
{
    [TestClass]
    public class WhenUninitialized
    {
        [TestMethod]
        public void UninitializedState_DecidesToInitialize()
        {
            new DeflateLogic().Decide(null, new DeflateStreamView(), false)
                .Action.ShouldBe(DeflateAction.Initialize);
        }

        [TestMethod]
        public void
            DecidingWhileUninitialized_ShouldTransitionToCompressingState()
        {
            new DeflateLogic().Decide(null, new DeflateStreamView(), false)
                .NewLogic.State.ShouldBe(DeflateLogicState.Compressing);
        }
    }

    [TestClass]
    public class WhenCompressing
    {
        [TestMethod]
        public void
            DecompressingWithoutInputSpace_ShouldRequestMoreOutputSpace()
        {
            new DeflateLogic(DeflateLogicState.Compressing)
                .Decide(
                    new DeflateCallResult(
                        ZFlushValue.Z_NO_FLUSH,
                        NonFatalReturnCode.Z_OK),
                    new DeflateStreamView(0, 1),
                    false)
                .Action
                .ShouldBe(DeflateAction.MakeRoomInInputBuffer);
        }

        [TestMethod]
        public void
            DecompressingWithoutOutputSpace_ShouldRequestMoreOutputSpace()
        {
            new DeflateLogic(DeflateLogicState.Compressing)
                .Decide(
                    new DeflateCallResult(
                        ZFlushValue.Z_NO_FLUSH,
                        NonFatalReturnCode.Z_OK),
                    new DeflateStreamView(),
                    false)
                .Action
                .ShouldBe(DeflateAction.MakeRoomInOutputBuffer);
        }

        [TestMethod]
        public void
            DecompressingWithEnoughOutputSpace_ShouldRequestCallToDeflate()
        {
            new DeflateLogic(DeflateLogicState.Compressing)
                .Decide(
                    new DeflateCallResult(
                        ZFlushValue.Z_NO_FLUSH,
                        NonFatalReturnCode.Z_OK),
                    new DeflateStreamView(1, 1),
                    false)
                .Action
                .ShouldBe(DeflateAction.CallDeflate(ZFlushValue.Z_NO_FLUSH));
        }

        [TestMethod]
        public void
            DecidingWhenReachingEndOfInputAndCompressing_TransitionsToFinishingState()
        {
            var result = new DeflateLogic(DeflateLogicState.Compressing)
                .Decide(
                    new DeflateCallResult(
                        ZFlushValue.Z_NO_FLUSH,
                        NonFatalReturnCode.Z_OK),
                    new DeflateStreamView(10, 10),
                    true);

            result.Action.ShouldBe(
                DeflateAction.CallDeflate(ZFlushValue.Z_FINISH));
            result.NewLogic.State.ShouldBe(DeflateLogicState.Finishing);
        }

        [TestMethod]
        public void
            WhenDecidingInCompressingStateWithoutPreviousDeflateReturnValue_ThenDecisionIsToCallDeflate()
        {
            var result = new DeflateLogic(DeflateLogicState.Compressing)
                .Decide(
                    null,
                    new DeflateStreamView(10, 12),
                    false);

            result.NewLogic.State.ShouldBe(DeflateLogicState.Compressing);
            result.Action.ShouldBe(
                DeflateAction.CallDeflate(ZFlushValue.Z_NO_FLUSH));
        }
    }

    [TestClass]
    public class WhenFinishing
    {
        [TestMethod]
        public void
            DecidingWhileFinishingAndNoOutputSpace_RequestsMoreOutputSpace()
        {
            var result = new DeflateLogic(DeflateLogicState.Finishing)
                .Decide(
                    new DeflateCallResult(
                        ZFlushValue.Z_FINISH,
                        NonFatalReturnCode.Z_OK),
                    new DeflateStreamView(),
                    true);

            result.Action.ShouldBe(DeflateAction.MakeRoomInOutputBuffer);
            result.NewLogic.State.ShouldBe(DeflateLogicState.Finishing);
        }

        [TestMethod]
        public void StreamEndReturnCode_ShouldTransitionToFinishedState()
        {
            new DeflateLogic(DeflateLogicState.Finishing)
                .Decide(
                    new DeflateCallResult(
                        ZFlushValue.Z_FINISH,
                        NonFatalReturnCode.Z_STREAM_END),
                    new DeflateStreamView(0, 12),
                    true)
                .NewLogic.State.ShouldBe(DeflateLogicState.Finished);
        }

        [TestMethod]
        public void NotUsingZFinishWhenFinishingStream_ShouldThrow()
        {
            Func<object> action = () =>
                new DeflateLogic(DeflateLogicState.Finishing)
                    .Decide(
                        new DeflateCallResult(
                            ZFlushValue.Z_NO_FLUSH,
                            NonFatalReturnCode.Z_OK),
                        new DeflateStreamView(),
                        false);

            action.ShouldThrow<ArgumentException>();
        }

        [TestMethod]
        public void DecidingWhenStreamIsFinished_ShouldThrow()
        {
            Func<object> action = () =>
                new DeflateLogic(DeflateLogicState.Finished)
                    .Decide(
                        new DeflateCallResult(),
                        new DeflateStreamView(),
                        false);

            action.ShouldThrow<InvalidOperationException>();
        }

        [TestMethod]
        public void DecidingWhenStreamIsFinishing_ContinuesWhileReturnCodeIsOk()
        {
            var result = new DeflateLogic(DeflateLogicState.Finishing)
                .Decide(
                    new DeflateCallResult(
                        ZFlushValue.Z_FINISH,
                        NonFatalReturnCode.Z_OK),
                    new DeflateStreamView(0, 12),
                    true);

            result.NewLogic.State.ShouldBe(DeflateLogicState.Finishing);
            result.Action.ShouldBe(
                DeflateAction.CallDeflate(ZFlushValue.Z_FINISH));
        }
    }

    [TestClass]
    public class WhenFinished
    {
        [TestMethod]
        public void TestTest()
        {
        }
    }

    public static IEnumerable<object[]> AllDeflateLogicStates()
    {
        return Enum.GetValues<DeflateLogicState>()
            .Select(state => new object[] { state });
    }

    public static IEnumerable<object[]> AllInitializedDeflateLogicStates()
    {
        return Enum.GetValues<DeflateLogicState>()
            .Where(state => state != DeflateLogicState.Uninitialized)
            .Select(state => new object[] { state });
    }

    [TestMethod]
    [DynamicData(nameof(AllDeflateLogicStates))]
    public void ReceivingNeedDictionaryReturnCode_ThrowsException(
        DeflateLogicState state)
    {
        Func<object> action = () => new DeflateLogic(state).Decide(
            new DeflateCallResult(
                ZFlushValue.Z_NO_FLUSH,
                NonFatalReturnCode.Z_NEED_DICT),
            new DeflateStreamView(0, 1),
            false);
        action.ShouldThrow<UnreachableException>();
    }

    [TestMethod]
    [DynamicData(nameof(AllInitializedDeflateLogicStates))]
    public void ReceivingBufferErrorReturnCodeInInitializedStates_ShouldThrow(
        DeflateLogicState state)
    {
        Func<object> action = () => new DeflateLogic(state)
            .Decide(
                new DeflateCallResult(
                    ZFlushValue.Z_NO_FLUSH,
                    NonFatalReturnCode.Z_BUF_ERROR),
                new DeflateStreamView(),
                false);

        action.ShouldThrow<UnreachableException>();
    }
}
