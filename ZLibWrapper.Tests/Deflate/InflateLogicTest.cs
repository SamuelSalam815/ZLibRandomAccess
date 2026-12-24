using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibBindings.Constants;
using ZLibWrapper.Deflate;
using ZLibWrapper.Extensions;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(InflateLogic))]
public class InflateLogicTest
{

    [TestMethod]
    [DataRow(null)]
    public void InflateShouldEnd_WhenThereIsNoMoreOutputSpace(NonFatalReturnCode? returnCode)
    {
        new InflateLogic().ShouldContinue(returnCode, 0).ShouldBeTrue();
    }
}
