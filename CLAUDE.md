# CLAUDE.md

Guidance for Claude Code working in this repository.

## Current state

This is a Windows-only .NET 11 rewrite of gzip random access on top of zlib. The active solution, `ArchiveAccessPointVisualizer.slnx`, contains `ZLibBindings`, `ZLibWrapper`, `ZLibBindings.Tests`, `ZLibWrapper.Tests`, `ZLibWrapper.CrashTests`, and `Benchmarking.Manual`.

`ZLibWrapper` has a gzip compression stream, a gzip decompression stream, and two random access approaches under `RandomAccess/`:

- **Full flush** (`RandomAccess/FullFlush`): a writing stream inserts `Z_FULL_FLUSH` points while compressing, and `FullFlushAccessPointIndex` records only offset pairs. It needs a file written by this library.
- **Sliding window** (`RandomAccess/SlidingWindow`): `GZipSlidingWindowAccessPointBuilder` decompresses an existing gzip file once and records a point with a 32 KB window at block boundaries in `SlidingWindowAccessPointIndex`.

Both approaches derive from `GZipRandomAccessStream<TIndex>`. Archive browsing/search and simulators are not implemented. The README still describes the former design, and `images/` holds graphs from it. Treat the source and solution as authoritative.

Benchmark work is planned in `Benchmarking.Manual/BENCHMARK-PLAN.md`: first a size comparison of full flush against sliding window (raw and compressed index), then latency.

## Build and test

Initialize the zlib submodule before building if it is not present:

```powershell
git submodule update --init
dotnet build ArchiveAccessPointVisualizer.slnx
dotnet build ArchiveAccessPointVisualizer.slnx -c Release
dotnet test ArchiveAccessPointVisualizer.slnx
dotnet test ZLibWrapper.Tests\ZLibWrapper.Tests.csproj --filter "FullyQualifiedName~<TestClassOrMethod>"
```

The projects target `net11.0-windows` (test projects use `net11.0-windows7.0`). Building `ZLibBindings` invokes CMake with the **Visual Studio 17 2022** generator and builds `zlib\build\Release\z.dll`, which is copied to the output. Windows, the .NET 11 SDK, CMake, and the Visual Studio 2022 C++ build tools are required.

Tests use MSTest and Shouldly. `ZLibWrapper.CrashTests` is a small executable used by a wrapper test to check a crash-prone input case.

## Project layout

- **`ZLibBindings`**: low-level `LibraryImport` declarations for `z.dll` using the C calling convention, plus zlib constants and native structs such as `z_stream_s` and `gz_header_s`. Keep native signatures and struct layouts consistent with the bundled zlib ABI; changes here can cause native memory corruption.
- **`ZLibWrapper`**: managed stream/lifetime helpers and zlib pump logic. `Deflate/` and `Inflate/` hold the gzip compression and decompression streams, and `RandomAccess/` holds the access point indexes, builders, and random access streams.
- **`ZLibBindings.Tests`** and **`ZLibWrapper.Tests`**: binding and wrapper unit tests; both are included in the solution test command above.
- **`ZLibWrapper.CrashTests`**: executable test helper referenced by `ZLibWrapper.Tests`.
- **`Benchmarking.Manual`**: console app for manual benchmark experiments; `Resources/` holds `enwik9` data. See `BENCHMARK-PLAN.md`.
