[CmdletBinding()]
param([string]$UnityYAMLMergePath)

$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot

function Invoke-ProjectGit {
    param([Parameter(ValueFromRemainingArguments = $true)][string[]]$GitArguments)
    & git -C $projectRoot @GitArguments
    if ($LASTEXITCODE -ne 0) { throw "git failed: $($GitArguments[0])" }
}

if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    throw 'Install Git for Windows, then reopen PowerShell.'
}
if (-not (Test-Path -LiteralPath (Join-Path $projectRoot '.git'))) {
    throw 'Run this script from a cloned DaCapo repository.'
}
$versionText = Get-Content -LiteralPath (Join-Path $projectRoot 'ProjectSettings/ProjectVersion.txt') -Raw
if ($versionText -notmatch '(?m)^m_EditorVersion:\s*(\S+)') { throw 'Unity version was not found.' }
$unityVersion = $Matches[1]
if (-not $UnityYAMLMergePath) {
    $UnityYAMLMergePath = Join-Path $env:ProgramFiles "Unity/Hub/Editor/$unityVersion/Editor/Data/Tools/UnityYAMLMerge.exe"
}
if (-not (Test-Path -LiteralPath $UnityYAMLMergePath -PathType Leaf)) {
    throw "Install Unity $unityVersion or supply -UnityYAMLMergePath with its UnityYAMLMerge.exe path."
}
$mergeExe = (Resolve-Path -LiteralPath $UnityYAMLMergePath).Path.Replace('\', '/')
# Quotes and percent signs have special meaning in a Git merge driver command.
if ($mergeExe -match '["%\r\n]') { throw 'Unsupported characters in UnityYAMLMerge path.' }
Invoke-ProjectGit lfs version
Invoke-ProjectGit lfs install --local
Invoke-ProjectGit config --local core.autocrlf false
Invoke-ProjectGit config --local fetch.prune true
Invoke-ProjectGit config --local pull.ff only
Invoke-ProjectGit config --local push.default simple
Invoke-ProjectGit config --local merge.unityyamlmerge.name 'Unity Smart Merge'
Invoke-ProjectGit config --local merge.unityyamlmerge.driver ('"' + $mergeExe + '" merge -h --force --fallback none "%O" "%B" "%A" "%A"')
Invoke-ProjectGit config --local merge.unityyamlmerge.recursive binary
Invoke-ProjectGit config --local merge.tool unityyamlmerge
Invoke-ProjectGit config --local mergetool.unityyamlmerge.trustExitCode false
Invoke-ProjectGit config --local mergetool.unityyamlmerge.cmd ('"' + $mergeExe + '" merge -p "$BASE" "$REMOTE" "$LOCAL" "$MERGED"')
Write-Host "Configured this repository for Unity $unityVersion, LFS, and Smart Merge."
Write-Host 'Global Git settings were not changed. Each teammate must run this script after cloning.'
