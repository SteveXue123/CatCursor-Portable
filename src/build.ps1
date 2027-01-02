param(
    [string]$Output,
    [string]$Original,
    [string]$Helper
)
$ErrorActionPreference = "Stop"
if (-not $Output) { $Output = Join-Path $PSScriptRoot "build\CatCursor.exe" }
if (-not $Original) { $Original = Join-Path $PSScriptRoot "CatCursor.original.exe" }
if (-not $Helper) { $Helper = Join-Path $PSScriptRoot "CatCursorDotSettings.exe" }
if (-not (Test-Path -LiteralPath $Original -PathType Leaf)) {
    throw "Original CatCursor executable not found. Pass -Original <path> or copy your original backup to src\CatCursor.original.exe first."
}
if (-not (Test-Path -LiteralPath $Helper -PathType Leaf)) { throw "Embedded settings and animation helper not found: $Helper" }
$env:CATCURSOR_ORIGINAL = (Resolve-Path -LiteralPath $Original).Path
$env:CATCURSOR_HELPER = (Resolve-Path -LiteralPath $Helper).Path
& python (Join-Path $PSScriptRoot "catcursor_build_v6.py") $Output
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE" }
