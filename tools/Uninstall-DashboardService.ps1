<#
.SYNOPSIS
    Removes the CommMgr Dashboard Windows service.

.DESCRIPTION
    Started by "Uninstall the Dashboard Service.cmd". Asks for administrator rights, then:
      1. stops and removes the service CommMgrDashboard
      2. removes the "CommMgr Dashboard" shortcuts (Start menu and Desktop)
      3. asks whether to delete the installed files (C:\Program Files\SQL Tools\CommMgrDashboard)

    Nothing else is touched: SqlCatalog's settings and your passwords stay, and the
    dashboard can still be run from Visual Studio.

.NOTES
    2026-12-09  LDB/Claude - Original
#>
[CmdletBinding()]
param(
    [switch]$Elevated,
    [string]$StartMenuFolder,
    [string]$DesktopFolder
)

$ErrorActionPreference = 'Stop'

$ServiceName = 'CommMgrDashboard'
$InstallDir  = Join-Path $env:ProgramFiles 'SQL Tools\CommMgrDashboard'

function Say([string]$Text)  { Write-Host "  $Text" }
function Good([string]$Text) { Write-Host "  OK: $Text" -ForegroundColor Green }
function Note([string]$Text) { Write-Host "  $Text" -ForegroundColor Yellow }

if (-not $Elevated) {
    Say 'Windows will ask for permission (a UAC prompt). Click Yes.'
    $argsList = @(
        '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-Elevated',
        '-StartMenuFolder', "`"$([Environment]::GetFolderPath('Programs'))`"",
        '-DesktopFolder', "`"$([Environment]::GetFolderPath('Desktop'))`""
    )
    try { $p = Start-Process powershell.exe -ArgumentList $argsList -Verb RunAs -Wait -PassThru }
    catch { Note 'Administrator rights were not given; nothing was removed.'; exit 1 }
    exit $p.ExitCode
}

Write-Host ''
Write-Host '  Removing the CommMgr Dashboard service' -ForegroundColor Cyan
Write-Host ''

$service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if ($service) {
    if ($service.Status -ne 'Stopped') {
        Stop-Service -Name $ServiceName -Force
        (Get-Service -Name $ServiceName).WaitForStatus('Stopped', (New-TimeSpan -Seconds 30))
    }
    & sc.exe delete $ServiceName | Out-Null
    Good 'Service stopped and removed.'
} else {
    Say 'The service was not installed.'
}

foreach ($folder in @($StartMenuFolder, $DesktopFolder)) {
    if (-not $folder) { continue }
    $lnk = Join-Path $folder 'CommMgr Dashboard.lnk'
    if (Test-Path -LiteralPath $lnk) { Remove-Item -LiteralPath $lnk -Force; Good "Removed $lnk" }
}

if (Test-Path -LiteralPath $InstallDir) {
    $a = (Read-Host "  Also delete the installed files in $InstallDir ?  Type Y or N, then press Enter").Trim()
    if ($a -match '^(y|yes)$') {
        Remove-Item -LiteralPath $InstallDir -Recurse -Force
        Good 'Files deleted.'
    } else {
        Say 'Files kept.'
    }
}

Write-Host ''
Good 'Done. SqlCatalog''s settings and your passwords were not touched.'
Write-Host ''
Read-Host '  Press Enter to close this window' | Out-Null
exit 0
