namespace Benchmarking.DataPrep;

/// <summary>
/// An endless read-only stream of pseudo-random bytes. The same seed gives the
/// same bytes. <see cref="Random"/> keeps its seeded sequence stable across
/// .NET versions for compatibility, which the benchmark relies on.
/// </summary>
public class SeededRandomStream(int seed) : Stream
{
    private readonly Random _random = new(seed);

    public override int Read(byte[] buffer, int offset, int count)
    {
        _random.NextBytes(buffer.AsSpan(offset, count));
        return count;
    }

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
