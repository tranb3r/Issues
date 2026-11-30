# ILLink re-embeds an input's embedded portable PDB

Repro for dotnet/runtime (area-Tools-ILLink): when symbols are kept
(`TrimmerRemoveSymbols=false`), the trimmer writes a type-17 embedded PDB in the output assembly for
every input whose PDB was embedded, while inputs with a separate PDB get a `<name>.pdb` side-car and
only the CodeView entry in the assembly.

## Run

```powershell
dotnet publish app\App.csproj -c Release -p:PublishDir=$PWD\out-embedded\
dotnet publish app\App.csproj -c Release -p:DebugType=portable -p:PublishDir=$PWD\out-portable\
```

## Expected result

```
out-embedded/EmbeddedLib.dll   11,264 bytes, no .pdb
  debug directory: CodeView(40), PdbChecksum(39), EmbeddedPortablePdb(7,406), Reproducible(0)

out-portable/EmbeddedLib.dll    4,096 bytes
out-portable/EmbeddedLib.pdb   12,356 bytes
  debug directory: CodeView(117), PdbChecksum(39), Reproducible(0)
```

Same IL, same trimming: the embedded storage costs 7,168 bytes inside the assembly, for data the
app has no use for when the PDB is uploaded to a symbol store instead.

The issue text to publish is in `issue.md`.
