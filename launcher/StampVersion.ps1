# Stamps the program version at build time.
#
# Called from WowHeadParser.csproj before compiling, both in
# Visual Studio on a developer machine and in GitHub Actions.
# It writes a small generated file with the assembly version
# attributes, so AssemblyInfo.cs itself is never modified and
# the Git working tree stays clean.
#
# Which version is stamped, in order:
#   1. -Version, when given (GitHub Actions passes the release
#      tag version, e.g. 1.0.1). The tag is the truth.
#   2. The newest version tag reachable from HEAD in the local
#      Git clone (git describe), e.g. v8.6.5 -> 8.6.5. Run
#      "git fetch --tags" if a fresh release tag is missing.
#   3. -FallbackVersion, when there is no Git clone or no tag
#      (for example building from a downloaded ZIP). The
#      fallback is also a floor for the Git version, so a clone
#      that has not fetched the latest tag yet never stamps a
#      version older than the current release.
#
# This script must never break the build just because Git is
# missing or the folder is not a clone: every failure falls
# back to -FallbackVersion.
param(
    [string]$Version = "",
    [string]$FallbackVersion = "8.6.5",
    [Parameter(Mandatory = $true)][string]$ProjectDir,
    [Parameter(Mandatory = $true)][string]$OutputFile
)

$ErrorActionPreference = "Continue"

function Test-VersionText([string]$Text) {
    return ($Text -match '^\d+\.\d+\.\d+$')
}

$stamped = $null

if (Test-VersionText $Version.Trim()) {
    $stamped = $Version.Trim()
}
else {
    $gitVersion = $null
    try {
        $tag = & git -C $ProjectDir describe --tags --abbrev=0 --match 'v[0-9]*.[0-9]*.[0-9]*' 2>$null
        if ($LASTEXITCODE -eq 0 -and $tag) {
            $candidate = ([string]$tag).Trim()
            if ($candidate.StartsWith("v")) { $candidate = $candidate.Substring(1) }
            if (Test-VersionText $candidate) { $gitVersion = $candidate }
        }
    }
    catch {
        $gitVersion = $null
    }

    if ($gitVersion -and ([version]$gitVersion -gt [version]$FallbackVersion)) {
        $stamped = $gitVersion
    }
    else {
        $stamped = $FallbackVersion
    }
}

$content = @"
using System.Reflection;

// Generated at build time by StampVersion.ps1 - do not edit.
// Local builds stamp the newest Git version tag (or the
// fallback version); GitHub Actions stamps the release tag.
[assembly: AssemblyVersion("$stamped.0")]
[assembly: AssemblyFileVersion("$stamped.0")]
[assembly: AssemblyInformationalVersion("$stamped")]
"@

$directory = Split-Path -Parent $OutputFile
if ($directory -and -not (Test-Path -LiteralPath $directory)) {
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
}

# Only rewrite when the version changed, so unchanged builds
# stay incremental instead of recompiling every time.
$existing = $null
if (Test-Path -LiteralPath $OutputFile) {
    $existing = Get-Content -LiteralPath $OutputFile -Raw
}
if ($existing -ne $content) {
    [System.IO.File]::WriteAllText($OutputFile, $content,
        (New-Object System.Text.UTF8Encoding($false)))
}

Write-Host "USBWebServer version: $stamped"
exit 0
