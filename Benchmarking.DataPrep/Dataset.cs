namespace Benchmarking.DataPrep;

/// <summary>
/// A vendor file. <paramref name="Md5"/> is the checksum the vendor publishes
/// (Zenodo API), checked after download, or <see langword="null"/> if the
/// vendor publishes none.
/// </summary>
public record VendorFile(string Uri, string FileName, string? Md5);

public record Dataset(string Name, VendorFile[] Files, Func<string, IEnumerable<Stream>> OpenUncompressedParts)
{
    /// <summary>
    /// Loghub Spark logs, from the Loghub Zenodo record 8196385. The tar.gz
    /// holds many log files; they count as one uncompressed stream in archive
    /// order.
    /// </summary>
    public static readonly Dataset Spark = new(
        "spark",
        [new VendorFile(
            "https://zenodo.org/api/records/8196385/files/Spark.tar.gz/content",
            "Spark.tar.gz",
            "31ddaff179f6c1ae5203770138156b17")],
        downloadDirectory => TarGzParts(Path.Combine(downloadDirectory, "Spark.tar.gz")));

    /// <summary>
    /// GH Archive events, hourly gzip files of JSON lines, for the first 8
    /// hours of 2026 (UTC). The hours count as one uncompressed stream in time
    /// order. GH Archive publishes no checksums.
    /// </summary>
    public static readonly Dataset GhArchive = CreateGhArchive();

    /// <summary>
    /// Wikipedia text, the first 10^9 bytes of an English Wikipedia dump
    /// (Matt Mahoney's enwik9). The vendor publishes no checksum of the zip,
    /// only of the uncompressed file: MD5 e206c3450ac99950df65bf70ef61a12d.
    /// </summary>
    public static readonly Dataset Enwik9 = new(
        "enwik9",
        [new VendorFile("https://mattmahoney.net/dc/enwik9.zip", "enwik9.zip", null)],
        downloadDirectory => ZipParts(Path.Combine(downloadDirectory, "enwik9.zip")));

    /// <summary>
    /// Incompressible data from a fixed seed. Nothing to download, so
    /// <c>standardize</c> generates it directly.
    /// </summary>
    public static readonly Dataset Random = new(
        "random",
        [],
        _ => [new SeededRandomStream(seed: 20260101)]);

    public static readonly Dataset[] All = [Spark, GhArchive, Enwik9, Random];

    private static IEnumerable<Stream> ZipParts(string path)
    {
        using var zip = System.IO.Compression.ZipFile.OpenRead(path);
        foreach (var entry in zip.Entries.Where(e => e.Length > 0))
        {
            using var data = entry.Open();
            yield return data;
        }
    }

    private static Dataset CreateGhArchive()
    {
        var names = Enumerable.Range(0, 8)
            .Select(hour => new DateTime(2026, 1, 1).AddHours(hour))
            .Select(time => $"{time:yyyy-MM-dd}-{time.Hour}.json.gz")
            .ToArray();
        return new Dataset(
            "gharchive",
            names.Select(name => new VendorFile($"https://data.gharchive.org/{name}", name, null)).ToArray(),
            downloadDirectory => GZipFileParts(names.Select(name => Path.Combine(downloadDirectory, name))));
    }

    private static IEnumerable<Stream> GZipFileParts(IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            using var file = File.OpenRead(path);
            using var gzip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionMode.Decompress);
            yield return gzip;
        }
    }

    private static IEnumerable<Stream> TarGzParts(string path)
    {
        using var file = File.OpenRead(path);
        using var gzip = new System.IO.Compression.GZipStream(file, System.IO.Compression.CompressionMode.Decompress);
        using var tar = new System.Formats.Tar.TarReader(gzip);
        while (tar.GetNextEntry(copyData: false) is { } entry)
        {
            // Skips directories and macOS "._" resource fork files.
            if (entry.DataStream is { } data && !Path.GetFileName(entry.Name).StartsWith("._"))
            {
                yield return data;
            }
        }
    }
}
