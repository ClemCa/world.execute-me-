# Compiler bootstrap

## Layout

| Path | Purpose |
| --- | --- |
| `WorldCompiler.csproj` | `net10.0` console project, binary name `wec`. |
| `Program.cs` | CLI skeleton: `--version`, `--help`, `check <file>`. |
| `lib/ClemToken.dll` | Vendored ClemToken **1.8.3** managed library. |

## Build and run

```powershell
dotnet build compiler\WorldCompiler.csproj
.\compiler\run.ps1 --version
```

Do not use `dotnet run` here: CoreCLR rejects an application path containing `;`,
and the repository folder name ends with one. `run.ps1` resolves the 8.3 short
path before launching.

`check` is a placeholder: it confirms the file exists and reports that no grammar
is loaded yet. It does not parse.