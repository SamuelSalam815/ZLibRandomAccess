using Shouldly;
using ZLibWrapper.Deflate;

internal class Program
{
    public static void Main(string[] args)
    {
        switch (args[0])
        {
            case "Write_ThrowsArgumentOutOfRange_WhenCountExceedsBuffer":
            {
                var action = () =>
                {
                    var outputStream = new MemoryStream();
                    using var writer =
                        new GZipCompressionStream(outputStream, true);
                    writer.Write([], 1, 1);
                };
                action.ShouldThrow<ArgumentOutOfRangeException>();
                break;
            }
            default:
                throw new Exception($"Unknown test '{args[0]}'");
        }
    }
}
