param(
    [string]$ProjectPath = (Join-Path $PSScriptRoot 'KubLog.csproj'),
    [switch]$WhatIf
)
$ErrorActionPreference = 'Stop'
$resolvedProject = (Resolve-Path -LiteralPath $ProjectPath).Path
$content = [IO.File]::ReadAllText($resolvedProject)
$match = [regex]::Match($content, '<Version>(\d+)\.(\d+)\.(\d+)</Version>')
if (!$match.Success) { throw 'Keine dreiteilige Version im Projekt gefunden.' }
$major = [int]$match.Groups[1].Value
$minor = [int]$match.Groups[2].Value
$patch = [int]$match.Groups[3].Value
if ($patch -gt 100) { throw 'Die letzte Versionsstelle darf maximal 100 sein.' }
if ($patch -eq 100) { $minor++; $patch = 0 } else { $patch++ }
$next = "$major.$minor.$patch"
if (!$WhatIf) {
    $updated = $content.Remove($match.Index, $match.Length).Insert($match.Index, "<Version>$next</Version>")
    [IO.File]::WriteAllText($resolvedProject, $updated, [Text.UTF8Encoding]::new($false))
}
Write-Output "v.$next"
