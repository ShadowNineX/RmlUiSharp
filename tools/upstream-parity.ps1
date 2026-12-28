#requires -Version 7.0
[CmdletBinding()]
param(
    [switch]$Offline,
    [switch]$SelfTest,
    [string]$OutputDirectory = 'artifacts/upstream-parity'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$root = Split-Path $PSScriptRoot -Parent

function Get-InventoryRows([string]$fileName, [string[]]$lines) {
    $section = ''
    $classified = 0
    $lineNumber = 0
    foreach ($line in $lines) {
        $lineNumber++
        if ($line -match '^## (.+)$') {
            if ($section -and $classified -eq 0) {
                [pscustomobject]@{ File = $fileName; Header = $section; Line = $sectionLine; Status = 'Manual'; Api = ''; Mapping = 'Read the prose in this section.' }
            }
            $section = $Matches[1]
            $sectionLine = $lineNumber
            $classified = 0
        } elseif ($section -and $line -match '^\|\s*(?<api>[^|]+?)\s*\|\s*(?<status>Available|Partial|Gap|Internal)\b(?<detail>.*)\|\s*$') {
            $classified++
            [pscustomobject]@{
                File = $fileName; Header = $section; Line = $lineNumber
                Status = $Matches.status; Api = $Matches.api
                Mapping = ($Matches.status + $Matches.detail).Trim()
            }
        }
    }
    if ($section -and $classified -eq 0) {
        [pscustomobject]@{ File = $fileName; Header = $section; Line = $sectionLine; Status = 'Manual'; Api = ''; Mapping = 'Read the prose in this section.' }
    }
}

function Get-HeaderMap($tree) {
    if ($tree.truncated -ne $false) { throw 'Upstream tree is truncated or incomplete; cannot report parity.' }
    $map = [System.Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    foreach ($entry in $tree.tree) {
        if ($entry.type -ceq 'blob' -and $entry.path -cmatch '^Include/RmlUi/.+\.(h|hpp|inl)$') {
            $map.Add([string]$entry.path, [string]$entry.sha)
        }
    }
    if ($map.Count -eq 0) { throw 'Upstream include tree contains no headers.' }
    return ,$map
}

function Compare-Headers($before, $after) {
    foreach ($path in @(@($before.Keys) + @($after.Keys) | Sort-Object -CaseSensitive -Unique)) {
        $old = $before.ContainsKey($path)
        $new = $after.ContainsKey($path)
        $status = if (!$old) { 'Added' } elseif (!$new) { 'Removed' } elseif ($before[$path] -cne $after[$path]) { 'Changed' } else { '' }
        if ($status) { [pscustomobject]@{ Status = $status; Path = $path } }
    }
}

function Get-GitHubJson([string]$endpoint) {
    $response = & gh api --method GET $endpoint
    if ($LASTEXITCODE -ne 0) { throw "GitHub API failed: $endpoint" }
    return ($response | Out-String | ConvertFrom-Json)
}

function Get-UpstreamSnapshot([string]$ref) {
    $encoded = [Uri]::EscapeDataString($ref)
    $commit = Get-GitHubJson "repos/mikke89/RmlUi/commits/$encoded"
    $treeSha = $commit.commit.tree.sha
    $tree = Get-GitHubJson "repos/mikke89/RmlUi/git/trees/$($treeSha)?recursive=1"
    if ($tree.sha -cne $treeSha) { throw 'Unexpected upstream tree identity.' }
    [pscustomobject]@{ Ref = $ref; Commit = $commit.sha; Headers = (Get-HeaderMap $tree) }
}

function Save-Text([string]$name, [string[]]$lines) {
    $path = Join-Path $OutputDirectory $name
    [IO.File]::WriteAllText($path, ($lines -join [char]10) + [char]10)
}

if ($SelfTest) {
    $rows = @(Get-InventoryRows 'fixture.md' @('## A.h', '| Get | Available.', '| Get | Available. |', '| Set | Partial: narrowed |', '| Delete | Gap. |', '## B.h', 'Prose only.'))
    if ($rows.Count -ne 4 -or ($rows.Status -join ',') -cne 'Available,Partial,Gap,Manual' -or $rows[-1].Line -ne 6) {
        throw 'Inventory status extraction failed.'
    }
    $old = Get-HeaderMap @{ truncated = $false; tree = @(
        @{type='blob';path='Include/RmlUi/A.h';sha='one'},
        @{type='blob';path='Include/RmlUi/B.hpp';sha='two'},
        @{type='blob';path='Include/RmlUi/C.inl';sha='same'},
        @{type='blob';path='Source/X.cpp';sha='ignored'}
    )}
    $new = Get-HeaderMap @{ truncated = $false; tree = @(
        @{type='blob';path='Include/RmlUi/A.h';sha='changed'},
        @{type='blob';path='Include/RmlUi/C.inl';sha='same'},
        @{type='blob';path='Include/RmlUi/D.h';sha='new'}
    )}
    $changes = @(Compare-Headers $old $new)
    if ($changes.Count -ne 3 -or ($changes.Status -join ',') -cne 'Changed,Removed,Added' -or @(Compare-Headers $old $old).Count -ne 0) {
        throw 'Header drift comparison failed.'
    }
    $rejectedTruncated = $false
    try { Get-HeaderMap @{ truncated = $true; tree = @() } | Out-Null } catch { $rejectedTruncated = $true }
    if (!$rejectedTruncated) { throw 'Incomplete upstream tree was accepted.' }
    Write-Output 'Parity tracker self-test passed (inventory rows, manual sections, added/removed/changed/unchanged headers and incomplete tree rejection).'
    return
}

$cmake = Get-Content -Raw -LiteralPath (Join-Path $root 'native/rmlui-rs/CMakeLists.txt')
if ($cmake -notmatch 'https://codeload\.github\.com/mikke89/RmlUi/tar\.gz/refs/tags/([^\s)]+)') {
    throw 'Could not identify the pinned RmlUi release in CMakeLists.txt.'
}
$pin = $Matches[1]
$checkout = & git -C $root rev-parse HEAD
if ($LASTEXITCODE -ne 0) { throw 'Could not identify the RmlUiSharp checkout.' }
$rows = @(Get-ChildItem -LiteralPath (Join-Path $root 'docs') -Filter '*-inventory.md' | Sort-Object Name | ForEach-Object {
    Get-InventoryRows $_.Name (Get-Content -LiteralPath $_.FullName)
})
if ($rows.Count -eq 0) { throw 'No inventory entries found.' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory, $root)
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
$counts = @($rows | Group-Object Status | Sort-Object Name)
$backlog = @('# Documented porting backlog', '', "Pinned upstream release: **$pin**. Inventory revision: [$checkout](https://github.com/ShadowNineX/RmlUiSharp/commit/$checkout).", '', 'Counts below are documented rows (often overload families), not individual methods, parity percentages or test coverage. Manual sections and unclassified prose still require review. Internal rows are listed separately in the JSON.', '', '| Status | Entries |', '| --- | ---: |')
foreach ($count in $counts) { $backlog += "| $($count.Name) | $($count.Count) |" }
Save-Text 'status-summary.md' $backlog
foreach ($status in @('Gap', 'Partial', 'Manual')) {
    $backlog += '', "## $status", ''
    foreach ($row in $rows | Where-Object Status -EQ $status) {
        $link = "https://github.com/ShadowNineX/RmlUiSharp/blob/$checkout/docs/$($row.File)#L$($row.Line)"
        $api = if ($row.Api) { " — $($row.Api)" } else { '' }
        $backlog += ('- [{0}]({1}){2}: {3}' -f $row.Header, $link, $api, $row.Mapping)
    }
}
Save-Text 'porting-backlog.md' $backlog
Save-Text 'porting-backlog.json' @(ConvertTo-Json -InputObject $rows -Depth 4)
Write-Output ("Pinned {0}: {1}" -f $pin, (($counts | ForEach-Object { "$($_.Name)=$($_.Count)" }) -join ', '))
if ($Offline) { return }

$latest = Get-GitHubJson 'repos/mikke89/RmlUi/releases/latest'
$repo = Get-GitHubJson 'repos/mikke89/RmlUi'
$baseline = Get-UpstreamSnapshot $pin
$stable = if ($latest.tag_name -ceq $pin) { $baseline } else { Get-UpstreamSnapshot $latest.tag_name }
$head = Get-UpstreamSnapshot $repo.default_branch
$comparisons = @()
$drift = @('# Upstream drift', '', "Pinned: $pin ([$($baseline.Commit)](https://github.com/mikke89/RmlUi/commit/$($baseline.Commit)))", '', 'Each changed header needs review; content changes include comments, overloads, types, fields, macros and inline implementations. Changes are not automatically classified as missing API, and unchanged headers do not prove behavioral parity.', '')
foreach ($candidate in @(@{Name='Latest stable release';Snapshot=$stable}, @{Name='Development branch';Snapshot=$head})) {
    $snapshot = $candidate.Snapshot
    $changes = @(Compare-Headers $baseline.Headers $snapshot.Headers)
    $comparisons += [pscustomobject]@{ Name=$candidate.Name; Ref=$snapshot.Ref; Commit=$snapshot.Commit; HeaderCount=$snapshot.Headers.Count; Changes=$changes }
    $drift += "## $($candidate.Name): $($snapshot.Ref)", '', "[Exact upstream commit](https://github.com/mikke89/RmlUi/commit/$($snapshot.Commit)) · [Full comparison](https://github.com/mikke89/RmlUi/compare/$($baseline.Commit)...$($snapshot.Commit))", '', "$($changes.Count) added, removed or changed headers (content-hash comparison).", ''
    if ($changes.Count -eq 0) { $drift += 'No header drift.'; continue }
    foreach ($change in $changes) {
        $commit = if ($change.Status -eq 'Removed') { $baseline.Commit } else { $snapshot.Commit }
        $path = ($change.Path.Split('/') | ForEach-Object { [Uri]::EscapeDataString($_) }) -join '/'
        $drift += "- **$($change.Status)** [$($change.Path)](https://github.com/mikke89/RmlUi/blob/$commit/$path)"
    }
}
Save-Text 'upstream-drift.md' $drift
Save-Text 'upstream-drift.json' @(ConvertTo-Json -InputObject @{ Pin=$pin; Commit=$baseline.Commit; HeaderCount=$baseline.Headers.Count; Comparisons=$comparisons } -Depth 6)
Write-Output ($drift -join [char]10)
