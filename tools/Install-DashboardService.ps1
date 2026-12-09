<#
.SYNOPSIS
    Installs or updates the CommMgr Dashboard as a Windows service.

.DESCRIPTION
    Started by "Install or Update the Dashboard Service.cmd" (in R:\Apps\CommMgrDashboard).
    One step at a time:

      1. Publishes the dashboard into $Deliverable (dotnet publish, Release)
      2. Asks Windows for administrator rights (one UAC prompt); the rest runs elevated
      3. Stops the service if it is running, and copies the published files to
         C:\Program Files\SQL Tools\CommMgrDashboard
      4. First install only (or with -ChangeAccount): creates the service, logged on
         as YOUR Windows account, so it can read your SqlCatalog passwords and
         settings. Asks for your Windows password once.
      5. Tells the service where SqlCatalog's settings and your passwords are
         (a service doesn't see your user environment variables, such as SQLCATALOG_HOME)
      6. Starts the service, waits until the dashboard answers, and opens it in the browser
      7. Puts "CommMgr Dashboard" shortcuts in the Start menu and on the Desktop

    Run it again after any change to the dashboard: it updates the files and restarts
    the service, without asking for the password again.

    The service:
      - name CommMgrDashboard, display name "CommMgr Dashboard"
      - starts automatically (delayed) when Windows starts, before anyone signs in
      - restarts itself if it stops unexpectedly
      - listens on http://localhost:5720 (this PC only)
      - logs problems to Event Viewer > Windows Logs > Application, source CommMgrDashboard

.PARAMETER ChangeAccount
    Ask for the Windows account and password again (for example after a password change).

.NOTES
    2026-12-09  LDB/Claude - Original
#>
[CmdletBinding()]
param(
    [switch]$ChangeAccount,

    # Used when the script restarts itself elevated: your paths, worked out before elevation.
    [switch]$Elevated,
    [string]$UserName,
    [string]$CatalogFolder,
    [string]$SecretsFile,
    [string]$DanceFolder,
    [string]$SleuthFile,
    [string]$StartMenuFolder,
    [string]$DesktopFolder
)

$ErrorActionPreference = 'Stop'

$ServiceName = 'CommMgrDashboard'
$DisplayName = 'CommMgr Dashboard'
$Port        = 5720
$Url         = "http://localhost:$Port"
$InstallDir  = Join-Path $env:ProgramFiles 'SQL Tools\CommMgrDashboard'

$ScriptDir   = if ($PSScriptRoot) { $PSScriptRoot } else { Split-Path -Parent $MyInvocation.MyCommand.Path }
$RepoRoot    = Split-Path -Parent $ScriptDir
$Deliverable = Join-Path $RepoRoot '$Deliverable'
$Project     = Join-Path $RepoRoot 'CommMgrDashboard\CommMgrDashboard.csproj'
$OpenScript  = Join-Path $ScriptDir 'Open-Dashboard.ps1'

# --- Helpers ------------------------------------------------------------------

function Show-Title([string]$Text) {
    Write-Host ''
    Write-Host ('=' * 66) -ForegroundColor Cyan
    Write-Host "  $Text" -ForegroundColor Cyan
    Write-Host ('=' * 66) -ForegroundColor Cyan
}
function Show-Step([int]$N, [int]$Of, [string]$Text) {
    Write-Host ''
    Write-Host "--- STEP $N of $Of :  $Text ---" -ForegroundColor Cyan
    Write-Host ''
}
function Say([string]$Text)  { Write-Host "  $Text" }
function Good([string]$Text) { Write-Host "  OK: $Text" -ForegroundColor Green }
function Note([string]$Text) { Write-Host "  $Text" -ForegroundColor Yellow }
function Ask-YesNo([string]$Question) {
    while ($true) {
        $a = (Read-Host "  $Question  Type Y or N, then press Enter").Trim()
        if ($a -match '^(y|yes)$') { return $true }
        if ($a -match '^(n|no)$')  { return $false }
        Note 'Please type Y or N.'
    }
}
function Stop-WithProblem([string]$Message) {
    Write-Host ''
    Write-Host "  PROBLEM: $Message" -ForegroundColor Red
    Write-Host ''
    Say 'Nothing more was done. A screenshot of this window is all Claude needs.'
    if ($Elevated) { Write-Host ''; Read-Host '  Press Enter to close this window' | Out-Null }
    exit 1
}
function Test-Admin {
    $id = [Security.Principal.WindowsIdentity]::GetCurrent()
    return (New-Object Security.Principal.WindowsPrincipal $id).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}
function Get-Service-OrNull {
    return Get-Service -Name $ServiceName -ErrorAction SilentlyContinue
}

# Grants an account the "Log on as a service" right (what services.msc does when you
# type an account on its Log On tab; creating a service from a script doesn't).
function Grant-LogOnAsService([string]$Account) {
    if (-not ('ServiceLogonRight' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Security.Principal;

public static class ServiceLogonRight
{
    [StructLayout(LayoutKind.Sequential)]
    struct LSA_UNICODE_STRING { public ushort Length; public ushort MaximumLength; public IntPtr Buffer; }

    [StructLayout(LayoutKind.Sequential)]
    struct LSA_OBJECT_ATTRIBUTES { public int Length; public IntPtr RootDirectory; public IntPtr ObjectName; public int Attributes; public IntPtr SecurityDescriptor; public IntPtr SecurityQualityOfService; }

    [DllImport("advapi32.dll")] static extern uint LsaOpenPolicy(IntPtr SystemName, ref LSA_OBJECT_ATTRIBUTES ObjectAttributes, int Access, out IntPtr PolicyHandle);
    [DllImport("advapi32.dll")] static extern uint LsaAddAccountRights(IntPtr PolicyHandle, byte[] AccountSid, LSA_UNICODE_STRING[] UserRights, int CountOfRights);
    [DllImport("advapi32.dll")] static extern uint LsaClose(IntPtr PolicyHandle);
    [DllImport("advapi32.dll")] static extern int LsaNtStatusToWinError(uint Status);

    public static void Grant(string account)
    {
        var sid = (SecurityIdentifier)new NTAccount(account).Translate(typeof(SecurityIdentifier));
        var sidBytes = new byte[sid.BinaryLength];
        sid.GetBinaryForm(sidBytes, 0);

        var attributes = new LSA_OBJECT_ATTRIBUTES();
        IntPtr policy;
        uint status = LsaOpenPolicy(IntPtr.Zero, ref attributes, 0x00000800 | 0x00000010, out policy); // POLICY_CREATE_ACCOUNT | POLICY_LOOKUP_NAMES
        if (status != 0) throw new System.ComponentModel.Win32Exception(LsaNtStatusToWinError(status));
        try
        {
            const string right = "SeServiceLogonRight";
            var name = new LSA_UNICODE_STRING
            {
                Buffer = Marshal.StringToHGlobalUni(right),
                Length = (ushort)(right.Length * 2),
                MaximumLength = (ushort)((right.Length + 1) * 2)
            };
            try
            {
                status = LsaAddAccountRights(policy, sidBytes, new[] { name }, 1);
                if (status != 0) throw new System.ComponentModel.Win32Exception(LsaNtStatusToWinError(status));
            }
            finally { Marshal.FreeHGlobal(name.Buffer); }
        }
        finally { LsaClose(policy); }
    }
}
'@
    }
    [ServiceLogonRight]::Grant($Account)
}

function Wait-ForDashboard([int]$Seconds) {
    $deadline = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $deadline) {
        try {
            # A small static file: answers as soon as the app is up, without touching a database.
            $r = Invoke-WebRequest -Uri "$Url/css/site.css" -UseBasicParsing -TimeoutSec 5
            if ($r.StatusCode -eq 200) { return $true }
        } catch { }
        Start-Sleep -Seconds 1
    }
    return $false
}

function Show-RecentServiceErrors {
    try {
        $events = Get-EventLog -LogName Application -Source $ServiceName -Newest 5 -After (Get-Date).AddMinutes(-10) -ErrorAction Stop |
                  Where-Object { $_.EntryType -in 'Error', 'Warning' }
        if ($events) {
            Note 'Recent messages from the dashboard (Event Viewer > Application):'
            foreach ($e in $events) { Say ("  " + ($e.Message -split "`n")[0]) }
        }
    } catch { }
}

function New-Shortcut([string]$Path, [string]$Target, [string]$Arguments, [string]$Icon, [string]$Description) {
    $shell = New-Object -ComObject WScript.Shell
    $lnk = $shell.CreateShortcut($Path)
    $lnk.TargetPath = $Target
    $lnk.Arguments = $Arguments
    $lnk.IconLocation = $Icon
    $lnk.Description = $Description
    $lnk.WorkingDirectory = $InstallDir
    $lnk.WindowStyle = 7   # minimized: the script only opens the browser
    $lnk.Save()
}

# ==============================================================================
#  Part 1 (as you, not elevated): publish, and note your folders
# ==============================================================================

if (-not $Elevated) {
    Show-Title 'CommMgr Dashboard service: install or update'

    Show-Step 1 7 'Publish the dashboard'
    if (-not (Test-Path -LiteralPath $Project)) { Stop-WithProblem "The project was not found: $Project" }
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { Stop-WithProblem 'dotnet was not found. Is the .NET 10 SDK installed?' }

    Say "Publishing to $Deliverable ..."
    & dotnet publish $Project -c Release -o $Deliverable --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { Stop-WithProblem 'The publish failed (see the messages above).' }
    Good 'Published.'

    # Your folders, worked out now: the service runs without your user environment variables.
    $appData = [Environment]::GetFolderPath('ApplicationData')
    $catalog = [Environment]::GetEnvironmentVariable('SQLCATALOG_HOME', 'User')
    if (-not $catalog) { $catalog = [Environment]::GetEnvironmentVariable('SQLCATALOG_HOME', 'Machine') }
    if (-not $catalog) { $catalog = Join-Path $appData 'SqlCatalog' }
    $dance = [Environment]::GetEnvironmentVariable('SQLDANCE_CONFIG', 'User')
    if (-not $dance) { $dance = [Environment]::GetEnvironmentVariable('SQLDANCE_CONFIG', 'Machine') }
    if (-not $dance) { $dance = Join-Path $appData 'SqlDance' }

    # A trailing \ would swallow the closing quote when these are passed to the elevated window.
    $catalog = $catalog.TrimEnd('\')
    $dance = $dance.TrimEnd('\')

    $me = [Security.Principal.WindowsIdentity]::GetCurrent().Name

    $argsList = @(
        '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', "`"$PSCommandPath`"", '-Elevated',
        '-UserName', "`"$me`"",
        '-CatalogFolder', "`"$catalog`"",
        '-SecretsFile', "`"$(Join-Path $appData 'SqlCatalog\secrets.json')`"",
        '-DanceFolder', "`"$dance`"",
        '-SleuthFile', "`"$(Join-Path $appData 'SqlSleuth\settings.json')`"",
        '-StartMenuFolder', "`"$([Environment]::GetFolderPath('Programs'))`"",
        '-DesktopFolder', "`"$([Environment]::GetFolderPath('Desktop'))`""
    )
    if ($ChangeAccount) { $argsList += '-ChangeAccount' }

    Show-Step 2 7 'Administrator rights'
    Say 'Windows will ask for permission (a UAC prompt). Click Yes.'
    Say 'The rest continues in a new window.'
    try {
        $p = Start-Process -FilePath 'powershell.exe' -ArgumentList $argsList -Verb RunAs -Wait -PassThru
    } catch {
        Stop-WithProblem 'Administrator rights were not given, so the service was not installed.'
    }
    if ($p.ExitCode -eq 0) { Good 'Finished. See the other window for the details.' }
    else { Note 'The second window reported a problem (see it for the details).' }
    exit $p.ExitCode
}

# ==============================================================================
#  Part 2 (elevated)
# ==============================================================================

Show-Title 'CommMgr Dashboard service: install or update (administrator)'
if (-not (Test-Admin)) { Stop-WithProblem 'This part needs administrator rights.' }

$existing = Get-Service-OrNull
$firstInstall = ($null -eq $existing)
if (-not (Test-Path -LiteralPath (Join-Path $Deliverable 'CommMgrDashboard.exe'))) {
    Stop-WithProblem "No CommMgrDashboard.exe in $Deliverable. The publish in step 1 should have made it."
}

# --- Step 3: copy the files ---------------------------------------------------

Show-Step 3 7 'Copy the published files'
if ($existing -and $existing.Status -ne 'Stopped') {
    Say 'Stopping the service ...'
    Stop-Service -Name $ServiceName -Force
    (Get-Service -Name $ServiceName).WaitForStatus('Stopped', (New-TimeSpan -Seconds 30))
    Good 'Stopped.'
}

# A dashboard started by hand (Start CommMgr Dashboard.cmd, or Visual Studio) on port 5720 would block the service.
$listener = Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue | Select-Object -First 1
if ($listener) {
    $proc = Get-Process -Id $listener.OwningProcess -ErrorAction SilentlyContinue
    Stop-WithProblem ("Port $Port is already in use by " + ($(if ($proc) { "$($proc.ProcessName) (process $($proc.Id))" } else { "another program" })) +
                      ". Close it (for example a dashboard started by hand) and run this again.")
}

New-Item -ItemType Directory -Force -Path $InstallDir | Out-Null
& robocopy.exe $Deliverable $InstallDir /MIR /R:3 /W:2 /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { Stop-WithProblem "Copying to $InstallDir failed (robocopy code $LASTEXITCODE)." }
Copy-Item -LiteralPath $OpenScript -Destination (Join-Path $InstallDir 'Open-Dashboard.ps1') -Force
Good "Copied to $InstallDir"

# --- Step 4: the service and its account --------------------------------------

Show-Step 4 7 'The service and its Windows account'

if ($firstInstall -or $ChangeAccount) {
    Say 'The service logs on as your Windows account, so it can read your SqlCatalog'
    Say 'passwords and settings. Windows needs your account password for that (once).'
    Say ''
    Note 'Type your Windows PASSWORD, not your PIN. If you sign in to Windows with a'
    Note 'Microsoft account, it is that account''s password.'
    Say ''

    $account = $UserName
    if (-not $account) { $account = [Security.Principal.WindowsIdentity]::GetCurrent().Name }

    try { Grant-LogOnAsService $account; Good "$account may log on as a service." }
    catch { Stop-WithProblem "Could not give $account the 'Log on as a service' right: $($_.Exception.Message)" }

    # So the dashboard can write to the Event Log (it can't create its source itself without admin rights).
    try {
        if (-not [Diagnostics.EventLog]::SourceExists($ServiceName)) { New-EventLog -LogName Application -Source $ServiceName }
    } catch { Note "Could not register the Event Log source: $($_.Exception.Message)" }

    $binPath = "`"$(Join-Path $InstallDir 'CommMgrDashboard.exe')`""
    $accepted = $false
    for ($try = 1; $try -le 3 -and -not $accepted; $try++) {
        $cred = Get-Credential -UserName $account -Message "Windows password for $account (the CommMgr Dashboard service logs on as you)"
        if (-not $cred) { Stop-WithProblem 'No password was entered, so the service was not set up.' }
        if (Get-Service-OrNull) {
            # Through WMI rather than sc.exe, so the password never appears on a command line.
            $svc = Get-CimInstance Win32_Service -Filter "Name='$ServiceName'"
            $r = Invoke-CimMethod -InputObject $svc -MethodName Change -Arguments @{
                StartName = $cred.UserName; StartPassword = $cred.GetNetworkCredential().Password }
            if ($r.ReturnValue -ne 0) { Stop-WithProblem "Windows refused the account change (code $($r.ReturnValue))." }
        } else {
            New-Service -Name $ServiceName -DisplayName $DisplayName -BinaryPathName $binPath `
                        -StartupType Automatic -Credential $cred `
                        -Description 'Monitors and controls CommMgr (Communications Manager). Open it with the CommMgr Dashboard shortcut, or http://localhost:5720.' | Out-Null
        }

        # Starting it is the only sure test of the password.
        try {
            Start-Service -Name $ServiceName -ErrorAction Stop
            $accepted = $true
        } catch {
            $msg = $_.Exception.InnerException.Message
            if (-not $msg) { $msg = $_.Exception.Message }
            if ($msg -match 'logon failure|1069|user name or password') {
                Note "Windows didn't accept that password (try $try of 3)."
            } else {
                # Logged on fine but failed for another reason: deal with it in step 6.
                $accepted = $true
            }
        }
    }
    if (-not $accepted) { Stop-WithProblem 'The password was not accepted 3 times. Run this again when ready.' }
    Stop-Service -Name $ServiceName -Force -ErrorAction SilentlyContinue

    & sc.exe config $ServiceName start= delayed-auto | Out-Null
    & sc.exe failure $ServiceName reset= 86400 actions= restart/60000/restart/60000/restart/300000 | Out-Null
    Good "Service '$DisplayName' set up: logs on as $account, starts with Windows, restarts if it stops."
} else {
    Good "Service '$DisplayName' already exists; keeping its account. (Use -ChangeAccount to change it.)"
}

# --- Step 5: where SqlCatalog's files are --------------------------------------

Show-Step 5 7 'Tell the service where your settings and passwords are'
$envValues = @(
    "ASPNETCORE_URLS=$Url",
    'ASPNETCORE_ENVIRONMENT=Production',
    "SqlCatalog__SettingsFolder=$CatalogFolder",
    "SqlCatalog__SecretsFile=$SecretsFile",
    "SqlCatalog__SqlDanceConfigFolder=$DanceFolder",
    "SqlCatalog__SqlSleuthSettingsFile=$SleuthFile"
)
New-ItemProperty -Path "HKLM:\SYSTEM\CurrentControlSet\Services\$ServiceName" -Name 'Environment' `
                 -PropertyType MultiString -Value $envValues -Force | Out-Null
Say "SqlCatalog settings:  $CatalogFolder"
Say "Your passwords:       $SecretsFile"
Say "SqlDance settings:    $DanceFolder"
if (-not (Test-Path -LiteralPath $CatalogFolder)) { Note "That SqlCatalog folder doesn't exist yet: the dashboard will show no databases." }
if (-not (Test-Path -LiteralPath $SecretsFile))   { Note "There is no passwords file there yet: open SqlCatalog once to create it." }

# A service can't see mapped network drives or SUBST drives.
$drive = Split-Path -Qualifier $CatalogFolder -ErrorAction SilentlyContinue
if ($drive) {
    $disk = Get-CimInstance Win32_LogicalDisk -Filter "DeviceID='$drive'" -ErrorAction SilentlyContinue
    $substs = (& subst.exe) -join "`n"
    if (($disk -and $disk.DriveType -eq 4) -or $substs -match [regex]::Escape("$drive\")) {
        Note "$drive is a network or SUBST drive, which a service may not see. If the dashboard shows"
        Note 'no databases, tell Claude: the folder can be given by its real path instead.'
    }
}
Good 'Done.'

# --- Step 6: start it ---------------------------------------------------------

Show-Step 6 7 'Start the service'
try { Start-Service -Name $ServiceName -ErrorAction Stop }
catch { Show-RecentServiceErrors; Stop-WithProblem "The service didn't start: $($_.Exception.Message)" }

Say "Waiting for the dashboard to answer at $Url ..."
if (Wait-ForDashboard 45) {
    Good 'The dashboard is running.'
} else {
    Show-RecentServiceErrors
    Stop-WithProblem "The service is running, but the dashboard didn't answer at $Url within 45 seconds."
}

# --- Step 7: shortcuts --------------------------------------------------------

Show-Step 7 7 'Shortcuts'
$psExe = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
$openArgs = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File `"$(Join-Path $InstallDir 'Open-Dashboard.ps1')`""
$icon = "$(Join-Path $InstallDir 'CommMgrDashboard.exe'),0"
foreach ($folder in @($StartMenuFolder, $DesktopFolder)) {
    if (-not $folder) { continue }
    $lnk = Join-Path $folder 'CommMgr Dashboard.lnk'
    New-Shortcut $lnk $psExe $openArgs $icon 'Opens the CommMgr Dashboard in the browser'
    Say "Shortcut: $lnk"
}
Good 'Done.'

Write-Host ''
Show-Title 'All done'
Say "The dashboard runs in the background as the Windows service '$DisplayName'."
Say 'Open it with the "CommMgr Dashboard" shortcut. Closing the browser leaves it running.'
Say 'After changing the dashboard, run "Install or Update the Dashboard Service" again.'
Write-Host ''
Start-Process $Url
Read-Host '  Press Enter to close this window' | Out-Null
exit 0
