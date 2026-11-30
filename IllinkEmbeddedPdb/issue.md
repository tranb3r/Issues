### Description

When symbols are preserved (`TrimmerRemoveSymbols=false` — the setting apps must use to keep the
debug IDs needed for symbolication), ILLink preserves the *storage* of the input's symbols.

For an assembly whose PDB is embedded (`<DebugType>embedded</DebugType>`), the trimmed output gets a
new `IMAGE_DEBUG_TYPE_EMBEDDED_PORTABLE_PDB` (type 17) entry holding the full regenerated PDB, in
addition to the CodeView (type 2) entry that ILLink writes anyway. For an input with a separate PDB,
the same assembly is written with only the CodeView entry, and the PDB is emitted as `<name>.pdb`
next to it.

The app therefore ships the library's PDB inside the assembly, although nothing needs it: the debug
ID used by symbolication tooling (Sentry, AppCenter, symbol servers) is in the CodeView entry and is
identical to the embedded PDB's id (verified with `System.Reflection.Metadata`: the standard reader
parses the blob and returns the same id). The storage form is a packaging decision of the library
author, but the trimmer is the last producer of the assembly, and it is the app that pays.

This is not exotic: `DebugType=embedded` is the default of `DotNet.ReproducibleBuilds`
("Embed symbols containing Source Link in the main file"), and is used by Humanizer,
CommunityToolkit.Maui, CommunityToolkit.Maui.Core, CommunityToolkit.Mvvm and Maui.Biometric.

Real impact, MAUI Android app, `TrimMode=full`, `net11.0-android37.2`, arm64, five such packages
referenced: keeping symbols adds 377,856 bytes to the trimmed assemblies, 364,544 of which are
re-embedded vendor PDBs:

| assembly | added bytes |
| --- | --- |
| Humanizer.dll | 210,944 |
| CommunityToolkit.Maui.dll | 94,208 |
| CommunityToolkit.Maui.Core.dll | 25,088 |
| CommunityToolkit.Mvvm.dll | 18,432 |
| Maui.Biometric.dll | 15,872 |

That is +373 KB on a 22.16 MB AAB (22.53 MB), for data that is not uploaded anywhere.

### Reproduction

Repro project: https://github.com/tranb3r/Issues/tree/main/IllinkEmbeddedPdb

`Directory.Build.props` sets `DebugType=embedded` for both projects (override to compare), and
`app/App.csproj` sets `PublishTrimmed=true`, `TrimMode=full`, `TrimmerRemoveSymbols=false`.

```
dotnet publish app/App.csproj -c Release -p:PublishDir=out-embedded/
dotnet publish app/App.csproj -c Release -p:DebugType=portable -p:PublishDir=out-portable/
```

Same IL and same trimming, only the storage of the input symbols differs:

```
out-embedded/EmbeddedLib.dll   11,264 bytes, no .pdb
  debug directory: CodeView(40), PdbChecksum(39), EmbeddedPortablePdb(7,406), Reproducible(0)

out-portable/EmbeddedLib.dll    4,096 bytes
out-portable/EmbeddedLib.pdb   12,356 bytes
  debug directory: CodeView(117), PdbChecksum(39), Reproducible(0)
```

The embedded storage costs 7,168 bytes inside the assembly (the 12,356-byte PDB, deflate
compressed), versus 0 in the assembly plus a side-car file the app does not have to ship.

### Expected

When ILLink keeps symbols, the PDB should be written as a separate file with only the CodeView entry
kept, regardless of how the input stored it — or the storage should be selectable.

### Suggested fix

`OutputStep.SaveSymbols` (`src/tools/illink/src/linker/Linker.Steps/OutputStep.cs`) sets
`WriteSymbols = true` and `SymbolWriterProvider = new CustomSymbolWriterProvider(...)`, which
delegates to Mono.Cecil's `DefaultSymbolWriterProvider`. That one returns the writer matching the
reader the module was loaded with (`module.SymbolReader`), so an embedded reader yields an embedded
writer.

Use a `PortablePdbWriterProvider` for the output (the trimmer's output is the app payload; its PDB
is normally uploaded to a symbol store rather than shipped), or expose a switch such as
`--symbol-storage=separate|embedded`.

The debug ID is unchanged either way: the CodeView entry and the embedded PDB share the same PDB id,
so consumers cannot observe the difference.

### Configuration

.NET SDK 11.0.100, Microsoft.NET.ILLink.Tasks 11.0.0, Windows 11 x64.

### Related

getsentry/sentry-dotnet#5582 assumes that keeping symbols only retains "each assembly's debug
directory". That holds for assemblies with separate PDBs, not for the ones shipping embedded PDBs.
