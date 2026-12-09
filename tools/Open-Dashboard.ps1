<#
.SYNOPSIS
    Opens the CommMgr Dashboard in the browser (the "CommMgr Dashboard" shortcut runs this).

.DESCRIPTION
    The dashboard itself runs in the background as the Windows service CommMgrDashboard,
    so this only opens the page; closing the browser leaves the service running.
    If the service is stopped, it offers to start it (Windows asks for administrator rights).

.NOTES
    2026-12-09  LDB/Claude - Original
#>
[CmdletBinding()]
param()

$ServiceName = 'CommMgrDashboard'
$Url         = 'http://localhost:5720'

Add-Type -AssemblyName System.Windows.Forms

function Show-Message([string]$Text, [string]$Buttons = 'OK', [string]$Icon = 'Information') {
    return [System.Windows.Forms.MessageBox]::Show($Text, 'CommMgr Dashboard', $Buttons, $Icon)
}

function Test-Dashboard {
    try {
        # A small static file: answers as soon as the app is up, without touching a database.
        $r = Invoke-WebRequest -Uri "$Url/css/site.css" -UseBasicParsing -TimeoutSec 3
        return $r.StatusCode -lt 500
    } catch {
        # Any HTTP answer means it is running; only "can't connect" means it isn't.
        return $null -ne $_.Exception.Response
    }
}

$service = Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
if (-not $service) {
    Show-Message ("The CommMgr Dashboard service is not installed on this PC.`n`n" +
                  "Run ""Install or Update the Dashboard Service"" in R:\Apps\CommMgrDashboard.") 'OK' 'Warning' | Out-Null
    exit 1
}

if ($service.Status -ne 'Running') {
    $answer = Show-Message ("The CommMgr Dashboard service is not running.`n`nStart it now? " +
                            "(Windows will ask for administrator rights.)") 'YesNo' 'Question'
    if ($answer -ne 'Yes') { exit 0 }
    try {
        Start-Process -FilePath 'sc.exe' -ArgumentList "start $ServiceName" -Verb RunAs -WindowStyle Hidden -Wait
    } catch {
        exit 0   # UAC prompt declined
    }
}

# Give it a moment to answer (it may have just started).
$deadline = (Get-Date).AddSeconds(30)
while (-not (Test-Dashboard) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 700 }

if (-not (Test-Dashboard)) {
    Show-Message ("The CommMgr Dashboard service didn't answer at $Url.`n`n" +
                  "Event Viewer > Windows Logs > Application (source CommMgrDashboard) may say why.") 'OK' 'Warning' | Out-Null
    exit 1
}

Start-Process $Url
