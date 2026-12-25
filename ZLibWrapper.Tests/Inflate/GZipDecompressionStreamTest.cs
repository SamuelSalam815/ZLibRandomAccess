using System.IO;
using System.IO.Compression;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;
using ZLibWrapper.Inflate;

namespace ZLibWrapper.Tests.Inflate;

[TestClass]
[TestSubject(typeof(GZipDecompressionStream))]
public class GZipDecompressionStreamTest
{

    [TestMethod]
    public void InitializeThenClose()
    {
        var outputStream = new MemoryStream();
        using (new GZipStream(outputStream, new ZLibCompressionOptions(),true))
        {
        }
        using (var reader = new StreamReader(
                   new GZipDecompressionStream(outputStream)))
        {
            reader.ReadToEnd().ShouldBeEmpty();
        }
    }
}
