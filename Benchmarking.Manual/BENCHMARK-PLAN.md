# Benchmark plan: full flush vs sliding window access points

Status: draft. Sections marked **TBD** are to be refined later.

## Question

Which access point approach gives the better storage and speed trade-off?

- **Full flush**: the compressor writes `Z_FULL_FLUSH` points. The index is tiny, but the file must be written by our compressor and compresses slightly worse.
- **Sliding window**: works on any existing gzip file and needs no recompression, but each access point stores a 32 KB window.

## Scope

- In scope: storage size (this plan's first phase), then random-read latency.
- Out of scope: multithreading and concurrency.

## Datasets

Four kinds of data. Each is a single uncompressed file.

| Kind | Source | Status |
|---|---|---|
| Wikipedia text | enwik (`Resources/enwik9.gz` already in repo) | have |
| JSON | TBD | to find |
| Application log | TBD | to find |
| Random data | generated with a fixed seed | to generate |

TBD: exact sources, file sizes (same size for all four, or natural sizes), where the files live (`Resources/` is in git, so large files probably need a download script instead).

## Phase 1: size comparison

Four size measurements per dataset and per access point spacing:

| # | Variant | Total size |
|---|---|---|
| A | Full-flush compressed file + full-flush index | file + index |
| B | Normal gzip compressed file (baseline) | file |
| C | Normal gzip file + sliding window index | file + index (32 KB windows raw) |
| D | Normal gzip file + compressed sliding window index | file + index (windows deflated) |

Steps:

1. Obtain the four uncompressed datasets (see Datasets).
2. Compress each with normal gzip, using `GZipCompressionStream` and no access points. This gives B.
3. Compress each with the full-flush writer (`GZipFullFlushAccessPointWritingStream`) at each spacing. Record the compressed size and the `FullFlushAccessPointIndex`. This gives A.
4. Build a `SlidingWindowAccessPointIndex` from each B file with `GZipSlidingWindowAccessPointBuilder` at each spacing. This gives C.
5. Compress the index windows for D.
6. Write one CSV row per dataset, variant and spacing: compressed bytes, index bytes, total bytes, access point count, ratio against uncompressed size, ratio against B.
7. Plot the CSV (total size against spacing, one line per variant, one chart per dataset).

Notes:

- The sliding builder places a point at the first deflate block boundary after each interval, so the real gap is at least the interval. Record the real point count, not the target count.
- Full flush and normal gzip must use the same compression level and settings.

TBD:

- Spacing values (candidates: 64 KB, 256 KB, 1 MB, 4 MB, 16 MB).
- Compression level (candidate: default level 6, maybe 1 and 9).
- Serialized index format for A and C. Size in memory and serialized size may differ.
- How D compresses the index: each window deflated separately, or the whole serialized index as one stream.
- Where the harness lives: a new project or `Benchmarking.Manual`, and how `benchmarks.ps1` runs it.

## Phase 2: random-read latency

TBD. Candidate measurements, to be chosen:

- Restore cost in isolation: full flush `inflateReset` against sliding window `inflateSetDictionary` and `inflatePrime`.
- Time for a random read, broken into index lookup, file I/O, restore, and inflating to the target offset.
- Read sizes (1 B, 4 KB, 1 MB) and access patterns (uniform random, Zipfian, forward skips).
- Warm against cold file cache, reporting p50 and p99.

## Phase 3: build costs

TBD. Candidate measurements:

- Compress time: normal gzip against full flush.
- Time to build a sliding window index from an existing file.
- Index serialize and load time, and memory footprint.

## Other open questions

TBD:

- Whether to include a BGZF-style multi-member gzip baseline.
- Whether to trim unused window bytes in sliding window points.
- Tooling for results (BenchmarkDotNet against a plain console harness). Phase 1 measures sizes, not time, so it probably needs no BenchmarkDotNet.
