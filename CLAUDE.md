# CLAUDE.md

Guidance for Claude Code working in this repository.

## Current state

This is a Windows-only .NET 11 rewrite focused on low-level zlib bindings and a managed gzip compression stream. The active solution, `ArchiveAccessPointVisualizer.slnx`, currently contains `ZLibBindings`, `ZLibWrapper`, `ZLibBindings.Tests`, `ZLibWrapper.Tests`, and `ZLibWrapper.CrashTests`.

The rewrite is incomplete: `GZipCompressionStream` can write gzip data through zlib, but `GZipDecompressionStream` is still a stub. `InflateLogic` exists, but it is not connected to a working decompression stream. `RecoveryPointOffset` is currently only a data record; recovery-point compression, seeking, archive browsing/search, simulators, and benchmark projects are not implemented in the active solution. Treat the source and solution as authoritative; the README still describes the former design.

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
- **`ZLibWrapper`**: managed stream/lifetime helpers and zlib pump logic. `DeflateLogic` selects `Z_NO_FLUSH` for writes and `Z_FINISH` on close. `GZipCompressionStream` currently provides gzip output; decompression and recovery-point behavior remain unfinished.
- **`ZLibBindings.Tests`** and **`ZLibWrapper.Tests`**: binding and wrapper unit tests; both are included in the solution test command above.
- **`ZLibWrapper.CrashTests`**: executable test helper referenced by `ZLibWrapper.Tests`.
