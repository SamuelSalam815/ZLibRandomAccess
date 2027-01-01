using Benchmarking.DataPrep;
using Spectre.Console;

// Prints one table per dataset from the files DataPrep wrote under BenchmarkData.
var dataDirectory = Path.Combine(FindRepositoryRoot(), "BenchmarkData");

var datasets = Dataset.All.ToList();
var unprepared = datasets.Where(d => !IsPrepared(d)).ToList();
if (unprepared.Count > 0)
{
    var unavailable = unprepared.Where(d => !HasSource(d)).ToList();
    foreach (var dataset in unavailable)
    {
        AnsiConsole.MarkupLine($"[yellow]{dataset.Name}: no download record, skipping. Run DataPrep download first.[/]");
        datasets.Remove(dataset);
    }

    var processable = unprepared.Except(unavailable).ToList();
    // Spectre cannot prompt without a terminal, so treat that as "no".
    if (processable.Count > 0
        && AnsiConsole.Profile.Capabilities.Interactive
        && AnsiConsole.Confirm($"Standardized or variant files are missing for [bold]{string.Join(", ", processable.Select(d => d.Name))}[/]. Process them from the downloaded data? (takes minutes)"))
    {
        foreach (var dataset in processable)
        {
            AnsiConsole.MarkupLine($"[bold]Processing {dataset.Name}[/]");
            var standardPath = StandardPath(dataset);
            Standardization.Standardize(dataset, DownloadDirectory(dataset), standardPath, force: false);
            Variants.Build(standardPath, VariantsDirectory(dataset), force: false);
        }
    }
    else
    {
        datasets.RemoveAll(processable.Contains);
    }
}

foreach (var dataset in datasets)
{
    var standardSize = SizeOf(StandardPath(dataset));
    var variantsDirectory = VariantsDirectory(dataset);

    var table = new Table()
        .Title($"[bold]{dataset.Name}[/]")
        .Border(TableBorder.Rounded)
        .AddColumn("Spacing")
        .AddColumn(new TableColumn("B: standard gz").RightAligned())
        .AddColumn(new TableColumn("A: full flush gz + index").RightAligned())
        .AddColumn(new TableColumn("C: standard gz + sliding index").RightAligned())
        .AddColumn(new TableColumn("D: standard gz + compressed sliding index").RightAligned());

    foreach (var (label, _) in Variants.Spacings)
    {
        var fullFlush = SizeOf(Path.Combine(variantsDirectory, $"full-flush-{label}.gz"))
                        + SizeOf(Path.Combine(variantsDirectory, $"full-flush-{label}.idx"));
        var sliding = standardSize + SizeOf(Path.Combine(variantsDirectory, $"sliding-{label}.idx"));
        var slidingCompressed = standardSize + SizeOf(Path.Combine(variantsDirectory, $"sliding-{label}.idx.gz"));

        table.AddRow(
            label,
            $"{standardSize:N0}",
            WithOverhead(fullFlush, standardSize),
            WithOverhead(sliding, standardSize),
            WithOverhead(slidingCompressed, standardSize));
    }

    AnsiConsole.Write(table);
}

AnsiConsole.MarkupLine("[grey]Bytes, with the increase over B in brackets.[/]");

string DownloadDirectory(Dataset dataset) => Path.Combine(dataDirectory, "downloads", dataset.Name);

// A dataset with nothing to download (random) is generated instead.
bool HasSource(Dataset dataset) =>
    dataset.Files.Length == 0 || File.Exists(Path.Combine(DownloadDirectory(dataset), "download.json"));

string StandardPath(Dataset dataset) => Path.Combine(dataDirectory, "standard", dataset.Name + ".gz");

string VariantsDirectory(Dataset dataset) => Path.Combine(dataDirectory, "variants", dataset.Name);

bool IsPrepared(Dataset dataset) =>
    File.Exists(StandardPath(dataset))
    && Variants.Spacings.All(spacing => File.Exists(Path.Combine(VariantsDirectory(dataset), $"sliding-{spacing.Label}.idx.gz")));

static long SizeOf(string path) =>
    File.Exists(path)
        ? new FileInfo(path).Length
        : throw new FileNotFoundException($"Missing {path}. Run DataPrep standardize and variants first.");

static string WithOverhead(long size, long baseline) =>
    $"{size:N0} [grey](+{(double)(size - baseline) / baseline:P2})[/]";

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
