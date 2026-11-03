param(
    [Parameter(ValueFromRemainingArguments = $true)]
    [string[]]$Rest
)

$ErrorActionPreference = "Stop"

$project = Join-Path $PSScriptRoot "WorldCompiler.csproj"
$exe = Join-Path $PSScriptRoot "bin\Release\net10.0\wec.exe"

if (-not (Test-Path $exe)) {
    dotnet build $project -c Release
}

# CoreCLR refuses to start when the application path contains ';'. The repository
# folder name ends with one, so resolve the 8.3 short path before launching.
$root = Split-Path -Parent $PSScriptRoot
$fso = New-Object -ComObject Scripting.FileSystemObject
$shortRoot = $fso.GetFolder($root).ShortPath
$shortExe = Join-Path $shortRoot "compiler\bin\Release\net10.0\wec.exe"

& $shortExe @Rest
exit $LASTEXITCODE
