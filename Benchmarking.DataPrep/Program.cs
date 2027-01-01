using System.Security.Cryptography;
using System.Text.Json;
using Benchmarking.DataPrep;
using System.CommandLine;
using ZLibWrapper.Deflate;

// 10^9 rather than 2^30 because enwik9 has exactly 10^9 bytes.
const long StandardSizeBytes = 1_000_000_000;

// Data goes to <repo root>/BenchmarkData: downloads/<dataset>/ and standard/<dataset>.gz.
var dataDirectory = Path.Combine(FindRepositoryRoot(), "BenchmarkData");

var datasetArgument = new Argument<string>("dataset") { Description = "Dataset to process" };
datasetArgument.AcceptOnlyFromAmong(Dataset.All.Select(d => d.Name).ToArray());
var forceOption = new Option<bool>("--force") { Description = "Redo work that already exists" };

var downloadCommand = new Command("download", "Download the vendor files unchanged, with a record of when") { datasetArgument, forceOption };
downloadCommand.SetAction((parseResult, cancellationToken) =>
{
    var dataset = Dataset.All.Single(d => d.Name == parseResult.GetRequiredValue(datasetArgument));
    return Download(dataset, Path.Combine(dataDirectory, "downloads", dataset.Name), parseResult.GetValue(forceOption));
});

var standardizeCommand = new Command("standardize", "Write the first 10^9 bytes of uncompressed data to a new gz file") { datasetArgument, forceOption };
standardizeCommand.SetAction(parseResult =>
{
    var dataset = Dataset.All.Single(d => d.Name == parseResult.GetRequiredValue(datasetArgument));
    Standardize(
        dataset,
        Path.Combine(dataDirectory, "downloads", dataset.Name),
        Path.Combine(dataDirectory, "standard", dataset.Name + ".gz"),
        parseResult.GetValue(forceOption));
});

var variantsCommand = new Command("variants", "Build the full flush and sliding window variants from the standardized file") { datasetArgument, forceOption };
variantsCommand.SetAction(parseResult =>
{
    var dataset = Dataset.All.Single(d => d.Name == parseResult.GetRequiredValue(datasetArgument));
    Variants.Build(
        Path.Combine(dataDirectory, "standard", dataset.Name + ".gz"),
        Path.Combine(dataDirectory, "variants", dataset.Name),
        parseResult.GetValue(forceOption));
});

var rootCommand = new RootCommand("Prepares the benchmark datasets") { downloadCommand, standardizeCommand, variantsCommand };
return await rootCommand.Parse(args).InvokeAsync();

static string FindRepositoryRoot()
{
    for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
    {
        if (directory.GetFiles("*.slnx").Length > 0)
        {
            return directory.FullName;
        }
    }

    throw new InvalidOperationException("No .slnx found above " + AppContext.BaseDirectory);
}

static async Task Download(Dataset dataset, string downloadDirectory, bool force)
{
    if (dataset.Files.Length == 0)
    {
        Console.WriteLine($"{dataset.Name} has nothing to download");
        return;
    }

    var recordPath = Path.Combine(downloadDirectory, "download.json");
    if (File.Exists(recordPath) && !force)
    {
        Console.WriteLine($"{recordPath} exists, skipping (--force to redownload)");
        return;
    }

    Directory.CreateDirectory(downloadDirectory);
    using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
    // Zenodo answers 403 to requests without a User-Agent, and asks clients to say who they are.
    http.DefaultRequestHeaders.UserAgent.ParseAdd("benchmark-data-prep (+https://github.com/SamuelSalam815/ZLibRandomAccess)");
    var records = new List<object>();
    foreach (var vendorFile in dataset.Files)
    {
        var path = Path.Combine(downloadDirectory, vendorFile.FileName);
        Console.WriteLine($"Downloading {vendorFile.Uri}");
        var startedUtc = DateTimeOffset.UtcNow;
        using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);
        long bytes = 0;
        using (var response = await http.GetAsync(vendorFile.Uri, HttpCompletionOption.ResponseHeadersRead))
        {
            response.EnsureSuccessStatusCode();
            await using var source = await response.Content.ReadAsStreamAsync();
            await using var target = File.Create(path);
            var buffer = new byte[1 << 20];
            int read;
            while ((read = await source.ReadAsync(buffer)) > 0)
            {
                md5.AppendData(buffer, 0, read);
                await target.WriteAsync(buffer.AsMemory(0, read));
                bytes += read;
            }
        }

        var actualMd5 = Convert.ToHexStringLower(md5.GetHashAndReset());
        if (vendorFile.Md5 != null && actualMd5 != vendorFile.Md5)
        {
            File.Delete(path);
            throw new InvalidDataException($"{vendorFile.FileName}: MD5 {actualMd5}, vendor publishes {vendorFile.Md5}");
        }

        records.Add(new { vendorFile.Uri, vendorFile.FileName, Bytes = bytes, Md5 = actualMd5, DownloadStartedUtc = startedUtc, DownloadFinishedUtc = DateTimeOffset.UtcNow });
    }

    File.WriteAllText(recordPath, JsonSerializer.Serialize(new { dataset.Name, Files = records }, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"Wrote {recordPath}");
}

static void Standardize(Dataset dataset, string downloadDirectory, string outputPath, bool force)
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
