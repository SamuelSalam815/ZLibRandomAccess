using ZLibWrapper.Inflate;

namespace Benchmarking.Manual;

class Program
{
    static void Main(string[] args)
    {
        using var reader = new GZipDecompressionStream(new FileStream("Resources/enwik9.gz", FileMode.Open, FileAccess.Read, FileShare.Read));
        reader.CopyTo(Stream.Null);
        using var writer = new StreamWriter(File.OpenWrite("deflate-block-count.txt"));
        var message = $"Found {reader.DeflateBlockBoundaryCount - 1:N0} blocks";
        writer.WriteLine(message);
        Console.WriteLine(message);
    }
}
