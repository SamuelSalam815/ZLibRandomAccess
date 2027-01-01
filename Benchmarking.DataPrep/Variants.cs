using ZLibWrapper.Deflate;
using ZLibWrapper.Inflate;
using ZLibWrapper.RandomAccess;
using ZLibWrapper.RandomAccess.FullFlush;
using ZLibWrapper.RandomAccess.SlidingWindow;

namespace Benchmarking.DataPrep;

/// <summary>
/// Builds the benchmark variants from a standardized gz file, at each access
/// point spacing:
/// <list type="bullet">
/// <item><c>full-flush-&lt;spacing&gt;.gz</c> and <c>.idx</c>: the standard data recompressed with full flush points, and its index (A).</item>
/// <item><c>sliding-&lt;spacing&gt;.idx</c>: a sliding window index of the standard file, windows raw (C).</item>
/// <item><c>sliding-&lt;spacing&gt;.idx.gz</c>: that serialized index compressed as one gzip stream (D).</item>
/// </list>
/// The standard file is the normal gzip baseline (B), so it is not copied.
/// </summary>
public static class Variants
{
    public static readonly (string Label, int Bytes)[] Spacings =
    [
        ("512k", 512 * 1024),
        ("1m", 1024 * 1024),
        ("2m", 2 * 1024 * 1024),
        ("4m", 4 * 1024 * 1024),
        ("8m", 8 * 1024 * 1024),
    ];

    private const int BufferSize = 1 << 16;

    public static void Build(string standardPath, string outputDirectory, bool force)
    {
        Directory.CreateDirectory(outputDirectory);
        foreach (var (label, bytes) in Spacings)
        {
            var fullFlushPath = Path.Combine(outputDirectory, $"full-flush-{label}.gz");
            var fullFlushIndexPath = Path.Combine(outputDirectory, $"full-flush-{label}.idx");
            var slidingPath = Path.Combine(outputDirectory, $"sliding-{label}.idx");
            var slidingCompressedPath = Path.Combine(outputDirectory, $"sliding-{label}.idx.gz");

            if (!force && File.Exists(slidingCompressedPath))
            {
                Console.WriteLine($"{label}: exists, skipping (--force to overwrite)");
                continue;
            }

            var fullFlushIndex = WriteFullFlush(standardPath, fullFlushPath, bytes);
            WriteAtomically(fullFlushIndexPath, stream => WriteFullFlushIndex(fullFlushIndex, stream));

            using var standard = File.OpenRead(standardPath);
            var slidingIndex = new GZipSlidingWindowAccessPointBuilder(bytes, standard).Build();
            WriteAtomically(slidingPath, stream => WriteSlidingWindowIndex(slidingIndex, stream));
            WriteAtomically(slidingCompressedPath, stream =>
            {
                using var gzip = new GZipCompressionStream(stream, leaveOpen: true, outputBufferSize: BufferSize);
                WriteSlidingWindowIndex(slidingIndex, gzip);
            });

            Console.WriteLine(
                $"{label}: full flush {new FileInfo(fullFlushPath).Length:N0} + {new FileInfo(fullFlushIndexPath).Length:N0} index bytes ({fullFlushIndex.Count:N0} points); " +
                $"sliding {new FileInfo(slidingPath).Length:N0} raw, {new FileInfo(slidingCompressedPath).Length:N0} compressed index bytes ({slidingIndex.Count:N0} points)");
        }
    }

    private static FullFlushAccessPointIndex WriteFullFlush(string standardPath, string outputPath, int spacingBytes)
    {
        var index = new FullFlushAccessPointIndex.Builder();
        long uncompressedLength = 0;
        WriteAtomically(outputPath, output =>
        {
            using var input = new GZipDecompressionStream(File.OpenRead(standardPath));
            using (var writer = new GZipFullFlushAccessPointWritingStream(
                       output,
                       leaveOpen: true,
                       accessPointByteInterval: spacingBytes,
                       outputBufferSize: BufferSize))
            {
                writer.AccessPointCreated += (_, point) => index.Add(point);
                input.CopyTo(writer, BufferSize);
                uncompressedLength = writer.UncompressedBytesWritten;
            }
        });
        return index.Build(uncompressedLength);
    }

    // Serialized formats are little-endian, and only size them; nothing reads them back yet.

    /// <summary>Uncompressed length (int64), point count (int32), then per point both offsets (int64 each).</summary>
    private static void WriteFullFlushIndex(FullFlushAccessPointIndex index, Stream stream)
    {
        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write(index.UncompressedLength);
        writer.Write(index.Count);
        foreach (var point in index)
        {
            writer.Write(point.OffsetInUncompressedStream);
            writer.Write(point.OffsetInCompressedStream);
        }
    }

    /// <summary>
    /// Uncompressed length (int64), point count (int32), then per point both
    /// offsets (int64 each), bits used in the previous block (byte), window length (int32) and the window.
    /// </summary>
    private static void WriteSlidingWindowIndex(SlidingWindowAccessPointIndex index, Stream stream)
    {
        using var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write(index.UncompressedLength);
        writer.Write(index.Count);
        foreach (var point in index)
        {
            writer.Write(point.OffsetInUncompressedStream);
            writer.Write(point.OffsetInCompressedStream);
            writer.Write((byte)point.PreviousBlockBitsUsed);
            writer.Write(point.Window.Length);
            writer.Write(point.Window);
        }
    }

    private static void WriteAtomically(string path, Action<Stream> write)
    {
        var partialPath = path + ".partial";
        using (var stream = File.Create(partialPath))
        {
            write(stream);
        }

        File.Move(partialPath, path, overwrite: true);
    }
}
