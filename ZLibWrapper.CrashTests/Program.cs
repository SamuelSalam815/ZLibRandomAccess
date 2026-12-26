using System.IO.Compression;
using Shouldly;
using ZLibWrapper.Deflate;
using ZLibWrapper.Inflate;

internal class Program
{
    public static void Main(string[] args)
    {
        switch (args[0])
        {
            case "Write_ThrowsArgumentOutOfRange_WhenRangeIsOutsideBuffer":
            {
                var buffer = new byte[int.Parse(args[1])];
                var offset = int.Parse(args[2]);
                var count = int.Parse(args[3]);
                var action = () =>
                {
                    var outputStream = new MemoryStream();
                    using var writer =
                        new GZipCompressionStream(outputStream, true);
                    writer.Write(buffer, offset, count);
                };
                action.ShouldThrow<ArgumentOutOfRangeException>();
                break;
            }
            case "Read_ThrowsArgumentOutOfRange_WhenRangeIsOutsideBuffer":
            {
                var buffer = new byte[int.Parse(args[1])];
                var offset = int.Parse(args[2]);
                var count = int.Parse(args[3]);
                var action = () =>
                {
                    var compressed = new MemoryStream();
                    using (var gzip = new GZipStream(
                               compressed,
                               CompressionMode.Compress,
                               true))
                    {
                    }

                    compressed.Position = 0;
                    using var reader = new GZipDecompressionStream(compressed);
                    reader.Read(buffer, offset, count);
                };
                action.ShouldThrow<ArgumentOutOfRangeException>();
                break;
            }
            default:
                throw new Exception($"Unknown test '{args[0]}'");
        }
    }
}
