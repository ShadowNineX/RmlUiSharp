# Run from the repository root after a Release build. Use a private tool path in CI.
param([string] $Coverlet = 'coverlet')

$ErrorActionPreference = 'Stop'
$root = (Get-Location).Path
$reports = Join-Path $root 'artifacts/coverage'
$null = New-Item -ItemType Directory -Force -Path $reports
$run = Join-Path $reports ([guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $run
$suites = Get-ChildItem -LiteralPath 'tests' -Directory -Filter 'RmlUiSharp*.Tests' | Sort-Object Name
if (!$suites) { throw 'No xUnit test projects found.' }

$previous = $null
foreach ($suite in $suites) {
    $assembly = Join-Path $suite.FullName "bin/Release/net11.0/$($suite.Name).dll"
    if (!(Test-Path -LiteralPath $assembly)) { throw "Build the solution before collecting coverage. Missing $assembly" }
    $final = $suite -eq $suites[-1]
    $format = if ($final) { 'lcov' } else { 'json' }
    $output = Join-Path $run ($suite.Name + $(if ($final) { '.info' } else { '.json' }))
    $argsForTool = @(
        $assembly, '--target', 'dotnet', '--targetargs', ('"{0}" --no-ansi --progress off' -f $assembly),
        '--include', '[RmlUiSharp*]*', '--exclude', '[*.Tests]*', '--format', $format,
        '--output', $output
    )
    if ($previous) { $argsForTool += '--merge-with', $previous }
    if ($Coverlet.EndsWith('.dll')) {
        & dotnet $Coverlet @argsForTool
    } else {
        & $Coverlet @argsForTool
    }
    if ($LASTEXITCODE) { throw "Coverage failed for $($suite.Name), exit $LASTEXITCODE." }
    $previous = $output
}

# Sonda reads the combined files in a different checkout, potentially on another OS.
$lines = foreach ($line in [IO.File]::ReadLines($previous)) {
    if ($line.StartsWith('SF:')) {
        $file = [IO.Path]::GetRelativePath($root, $line.Substring(3)).Replace('\', '/')
        "SF:$file"
    } else {
        $line
    }
}
if (!($lines -match '^SF:src/RmlUiSharp/')) { throw 'Coverage report is missing the core sources.' }
[IO.File]::WriteAllLines((Join-Path $reports 'coverage.info'), [string[]]$lines)
