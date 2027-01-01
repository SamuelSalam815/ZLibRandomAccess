using ZLibWrapper.Deflate;

namespace Benchmarking.DataPrep;

public static class Standardization
{
    // 10^9 rather than 2^30 because enwik9 has exactly 10^9 bytes.
    private const long StandardSizeBytes = 1_000_000_000;

    public static void Standardize(Dataset dataset, string downloadDirectory, string outputPath, bool force)
    {
        if (File.Exists(outputPath) && !force)
        {
            Console.WriteLine($"{outputPath} exists, skipping (--force to overwrite)");
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
        var partialPath = outputPath + ".partial";
        var remaining = StandardSizeBytes;
        using (var output = File.Create(partialPath))
        using (var gzip = new GZipCompressionStream(output, outputBufferSize: 1 << 16))
        {
            var buffer = new byte[1 << 16];
            foreach (var part in dataset.OpenUncompressedParts(downloadDirectory))
            {
                int read;
                while (remaining > 0 && (read = part.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining))) > 0)
                {
                    gzip.Write(buffer, 0, read);
                    remaining -= read;
                }

                if (remaining == 0)
                {
                    break;
                }
            }
        }

        if (remaining > 0)
        {
            File.Delete(partialPath);
            throw new InvalidDataException($"{dataset.Name} has only {StandardSizeBytes - remaining:N0} uncompressed bytes, need {StandardSizeBytes:N0}");
        }

        File.Move(partialPath, outputPath, overwrite: true);
        Console.WriteLine($"Wrote {outputPath} ({new FileInfo(outputPath).Length:N0} bytes)");
    }
}
