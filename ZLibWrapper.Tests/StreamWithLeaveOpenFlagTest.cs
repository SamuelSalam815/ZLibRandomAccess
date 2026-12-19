using System.IO;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Shouldly;

namespace ZLibWrapper.Tests;

[TestClass]
[TestSubject(typeof(StreamWithLeaveOpenFlag))]
public class StreamWithLeaveOpenFlagTest
{

    [TestMethod]
    public void ShouldInvokeCallbackWhenNotLeavingOpen()
    {
        var sut = new TestStreamClass(false);
        sut.Dispose();
        sut.DisposeAndLeaveOpenCount.ShouldBe(1);
    }

    [TestMethod]
    public void ShouldNotInvokeCallbackWhenLeavingOpen()
    {
        var sut = new TestStreamClass(true);
        sut.Dispose();
        sut.DisposeAndLeaveOpenCount.ShouldBe(0);
    }

    private class TestStreamClass(bool leaveOpen) : StreamWithLeaveOpenFlag(leaveOpen)
    {
        public int DisposeAndLeaveOpenCount;

        public override void Flush()
        {
            throw new System.NotImplementedException();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new System.NotImplementedException();
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new System.NotImplementedException();
        }

        public override void SetLength(long value)
        {
            throw new System.NotImplementedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new System.NotImplementedException();
        }

        public override bool CanRead { get; }
        public override bool CanSeek { get; }
        public override bool CanWrite { get; }
        public override long Length { get; }
        public override long Position { get; set; }

        protected override void OnDisposeAndNotLeavingOpen()
        {
            DisposeAndLeaveOpenCount++;
        }
    }

}
