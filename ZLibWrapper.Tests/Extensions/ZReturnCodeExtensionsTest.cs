using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibBindings.Constants;
using ZLibBindings.State;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Tests.Extensions;

[TestClass]
[TestSubject(typeof(ZReturnCodeExtensions))]
public unsafe class ZReturnCodeExtensionsTest
{
    private readonly string  _errorMessage;
    private readonly byte* _errorMessagePointer;

    public ZReturnCodeExtensionsTest()
    {
        _errorMessage = "This is a fatal error";
        _errorMessagePointer = (byte*)Marshal.StringToHGlobalAnsi(_errorMessage);
    }

    [TestMethod]
    [DataRow(ZReturnCode.Z_ERRNO)]
    [DataRow(ZReturnCode.Z_STREAM_ERROR)]
    [DataRow(ZReturnCode.Z_DATA_ERROR)]
    [DataRow(ZReturnCode.Z_MEM_ERROR)]
    [DataRow(ZReturnCode.Z_VERSION_ERROR)]
    public void FatalErrorCodes_ShouldThrowWithErrorMessage(ZReturnCode returnCode)
    {
        var action = () =>
        {
            var state = new z_stream_s{msg = _errorMessagePointer};
            returnCode.GuardAgainstFatalErrors(&state);
        };
        var exception = action.ShouldThrow<ZLibException>();
        exception.Message.ShouldContain(_errorMessage);
        exception.ReturnCode.ShouldBe(returnCode);
    }

    [TestMethod]
    [DataRow(ZReturnCode.Z_BUF_ERROR)]
    public void NonFatalErrors_ShouldPassThrough(ZReturnCode returnCode)
    {
        var state = new z_stream_s();
        returnCode.GuardAgainstFatalErrors(&state).ShouldBe((NonFatalReturnCode)returnCode);
    }

    [TestMethod]
    [DataRow(ZReturnCode.Z_OK)]
    [DataRow(ZReturnCode.Z_STREAM_END)]
    [DataRow(ZReturnCode.Z_NEED_DICT)]
    public void ReturnCodes_ShouldPassThrough(ZReturnCode returnCode)
    {
        var state = new z_stream_s();
        returnCode.GuardAgainstFatalErrors(&state).ShouldBe((NonFatalReturnCode)returnCode);
    }

    [TestMethod]
    public void AssertIsOk_DoesNotThrowOnOkErrorCode()
    {
        var action = () =>
        {
            ZReturnCode.Z_OK.AssertIsOk();
        };

        action.ShouldNotThrow();
    }

    public static IEnumerable<object[]> NonOkErrorCodes()
    {
        return Enum
            .GetValues<ZReturnCode>()
            .Where(value => value != ZReturnCode.Z_OK)
            .Select(value => new object[] {value});
    }

    [TestMethod]
    [DynamicData(nameof(NonOkErrorCodes))]
    public void AssertIsOk_ThrowsOnNonOkErrorCode(ZReturnCode returnCode)
    {
        var action = () =>
        {
            returnCode.AssertIsOk();
        };

        action.ShouldThrow<ZLibException>();
    }

    [TestMethod]
    [DataRow(NonFatalReturnCode.Z_OK)]
    [DataRow(NonFatalReturnCode.Z_STREAM_END)]
    public void AssertIs_DoesNotThrow_WhenReturnCodeMatches(NonFatalReturnCode returnCode)
    {
        var action = () => returnCode.AssertIs(returnCode);

        action.ShouldNotThrow();
    }

    [TestMethod]
    [DataRow(NonFatalReturnCode.Z_BUF_ERROR, NonFatalReturnCode.Z_OK)]
    [DataRow(NonFatalReturnCode.Z_OK, NonFatalReturnCode.Z_STREAM_END)]
    public void AssertIs_ThrowsWithBothReturnCodes_WhenReturnCodeDiffers(
        NonFatalReturnCode actual,
        NonFatalReturnCode expected)
    {
        var action = () => actual.AssertIs(expected);

        var exception = action.ShouldThrow<ZLibException>();
        exception.ReturnCode.ShouldBe((ZReturnCode)actual);
        exception.Message.ShouldContain(expected.ToString());
    }

    [TestMethod]
    [DataRow(NonFatalReturnCode.Z_OK)]
    [DataRow(NonFatalReturnCode.Z_STREAM_END)]
    public void AssertIsOneOf_DoesNotThrow_WhenReturnCodeIsEither(NonFatalReturnCode returnCode)
    {
        var action = () => returnCode.AssertIsOneOf(
            NonFatalReturnCode.Z_OK,
            NonFatalReturnCode.Z_STREAM_END);

        action.ShouldNotThrow();
    }

    [TestMethod]
    public void AssertIsOneOf_ThrowsWithAllReturnCodes_WhenReturnCodeIsNeither()
    {
        var action = () => NonFatalReturnCode.Z_BUF_ERROR.AssertIsOneOf(
            NonFatalReturnCode.Z_OK,
            NonFatalReturnCode.Z_STREAM_END);

        var exception = action.ShouldThrow<ZLibException>();
        exception.ReturnCode.ShouldBe((ZReturnCode)NonFatalReturnCode.Z_BUF_ERROR);
        exception.Message.ShouldContain(NonFatalReturnCode.Z_OK.ToString());
        exception.Message.ShouldContain(NonFatalReturnCode.Z_STREAM_END.ToString());
    }

    [TestCleanup]
    public void CleanUp()
    {
        Marshal.FreeHGlobal((IntPtr)_errorMessagePointer);
    }
}
