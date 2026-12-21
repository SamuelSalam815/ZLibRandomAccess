using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibBindings.Constants;
using ZLibWrapper.Deflate;

namespace ZLibWrapper.Tests.Deflate;

[TestClass]
[TestSubject(typeof(DeflateLogicV2))]
public class DeflateLogicV2Test
{

    [TestMethod]
    [DataRow(DeflateRequestType.Write, ZFlushValue.Z_NO_FLUSH)]
    [DataRow(DeflateRequestType.Close, ZFlushValue.Z_FINISH)]
    public void RequestType_MapsToExpectedFlushValue(DeflateRequestType requestType, ZFlushValue expectedFlushValue)
    {
        new DeflateLogicV2().GetFlushValue(requestType).ShouldBe(expectedFlushValue);
    }
}
