# Per-user logon task helpers for the Tutti node on Windows (L2-031, L2-041). Dot-source this file; it defines functions only.
#
#   Get-TuttiTaskXml -TrayPath <exe> -UserId <DOMAIN\user>   -> the task definition
#   Install-TuttiTask -AppDir <dir>                          -> registers and starts the task, waits for the node to answer
#   Uninstall-TuttiTask                                      -> quits the tray gracefully, stops and removes the task

$TuttiTaskName = 'Tutti Node'

function ConvertTo-TuttiXmlText([string]$Value) {
    [System.Security.SecurityElement]::Escape($Value)
}

function Get-TuttiTaskXml {
    param([Parameter(Mandatory)][string]$TrayPath, [Parameter(Mandatory)][string]$UserId)
    $command = ConvertTo-TuttiXmlText $TrayPath
    $folder = ConvertTo-TuttiXmlText (Split-Path -Parent $TrayPath)
    $user = ConvertTo-TuttiXmlText $UserId
    # Task Scheduler cannot restart sooner than a minute, so the tray restarts the node itself within 2 s; the task's
    # RestartOnFailure only covers the tray failing.
    @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.4" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <RegistrationInfo>
    <Description>Runs the Tutti node in your session while you are signed in. Installed by installer\windows\install.ps1.</Description>
  </RegistrationInfo>
  <Triggers>
    <LogonTrigger>
      <Enabled>true</Enabled>
      <UserId>$user</UserId>
    </LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id="Author">
      <UserId>$user</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>LeastPrivilege</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <IdleSettings>
      <StopOnIdleEnd>false</StopOnIdleEnd>
      <RestartOnIdle>false</RestartOnIdle>
    </IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>7</Priority>
    <RestartOnFailure>
      <Interval>PT1M</Interval>
      <Count>999</Count>
    </RestartOnFailure>
  </Settings>
  <Actions Context="Author">
    <Exec>
      <Command>$command</Command>
      <WorkingDirectory>$folder</WorkingDirectory>
    </Exec>
  </Actions>
</Task>
"@
}

function Get-TuttiAddress {
    $port = 7700
    $configured = 0
    if ([int]::TryParse($env:Tutti__Web__Port, [ref]$configured) -and $configured -gt 0 -and $configured -lt 65536) { $port = $configured }
    "http://localhost:$port"
}

function Install-TuttiTask {
    param([Parameter(Mandatory)][string]$AppDir)
    foreach ($exe in 'Tutti.Tray.exe', 'Tutti.Node.exe') {
        if (-not (Test-Path (Join-Path $AppDir $exe))) { throw "No $exe in $AppDir" }
    }
    $tray = Join-Path (Resolve-Path $AppDir).Path 'Tutti.Tray.exe'
    $user = [System.Security.Principal.WindowsIdentity]::GetCurrent().Name
    Register-ScheduledTask -TaskName $TuttiTaskName -Xml (Get-TuttiTaskXml -TrayPath $tray -UserId $user) -Force | Out-Null
    Start-ScheduledTask -TaskName $TuttiTaskName

    $address = Get-TuttiAddress
    $timeout = if ($env:TUTTI_HEALTH_TIMEOUT) { [int]$env:TUTTI_HEALTH_TIMEOUT } else { 30 }
    $deadline = (Get-Date).AddSeconds($timeout)
    do {
        try {
            if ((Invoke-WebRequest -Uri "$address/api/health" -TimeoutSec 2 -UseBasicParsing).StatusCode -eq 200) {
                Write-Output "Tutti is running at $address. It starts when you sign in, and its tray icon restarts it if it crashes."
                return
            }
        } catch { Start-Sleep -Milliseconds 500 }
    } while ((Get-Date) -lt $deadline)
    throw "The task started, but the node did not answer at $address within $timeout s. See $env:LOCALAPPDATA\Tutti\tray.log"
}

# Installer tests provide their own shutdown function so they never signal the signed-in user's tray.
if (-not (Get-Command Stop-TuttiTray -CommandType Function -ErrorAction SilentlyContinue)) {
    function Stop-TuttiTray {
        $quit = $null
        if ([System.Threading.EventWaitHandle]::TryOpenExisting('Local\Tutti.Tray.Quit', [ref]$quit)) {
            $quit.Set() | Out-Null
            $quit.Dispose()
            Get-Process -Name 'Tutti.Tray' -ErrorAction SilentlyContinue | Wait-Process -Timeout 70 -ErrorAction SilentlyContinue
        }
    }
}

function Uninstall-TuttiTask {
    # Let the node run its graceful stop (up to 60 s) before ending the task.
    Stop-TuttiTray
    if (Get-ScheduledTask -TaskName $TuttiTaskName -ErrorAction SilentlyContinue) {
        Stop-ScheduledTask -TaskName $TuttiTaskName
        Unregister-ScheduledTask -TaskName $TuttiTaskName -Confirm:$false
    }
    Write-Output "Tutti is removed. Your data stays in $env:LOCALAPPDATA\Tutti."
}

# The inbound Windows Firewall rule for the mesh (L2-031 AC4, L2-010). Without it a Public network drops the other nodes'
# announcements, and Windows never shows its "Allow access?" prompt for a node started by a task.
#
#   Get-TuttiFirewallCommand -NodePath <exe>   -> the command that replaces the rule
#   Install-TuttiFirewallRule -NodePath <exe>  -> runs it, asking for approval when not elevated; warns if declined
#   Uninstall-TuttiFirewallRule                -> removes the rule, asking for approval only if there is one

$TuttiFirewallRuleName = 'Tutti mesh'

function Get-TuttiMeshPorts {
    $ports = @(47700, 47701)
    $names = 'Tutti__Mesh__MulticastPort', 'Tutti__Mesh__UnicastPort'
    for ($i = 0; $i -lt 2; $i++) {
        $configured = 0
        $value = [Environment]::GetEnvironmentVariable($names[$i])
        if ([int]::TryParse($value, [ref]$configured) -and $configured -gt 0 -and $configured -lt 65536) { $ports[$i] = $configured }
    }
    $ports
}

function ConvertTo-TuttiPowerShellLiteral([string]$Value) { "'" + $Value.Replace("'", "''") + "'" }

function Get-TuttiFirewallCommand {
    param([Parameter(Mandatory)][string]$NodePath)
    $name = ConvertTo-TuttiPowerShellLiteral $TuttiFirewallRuleName
    $program = ConvertTo-TuttiPowerShellLiteral $NodePath
    $ports = (Get-TuttiMeshPorts) -join ','
    "Remove-NetFirewallRule -DisplayName $name -ErrorAction SilentlyContinue; " +
    "New-NetFirewallRule -DisplayName $name -Description 'Lets other Tutti computers on this network reach the node. Added by installer\windows\install.ps1.' " +
    "-Direction Inbound -Protocol UDP -LocalPort $ports -RemoteAddress LocalSubnet -Program $program -Action Allow -Profile Any | Out-Null"
}

function Test-TuttiElevated {
    ([System.Security.Principal.WindowsPrincipal][System.Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
        [System.Security.Principal.WindowsBuiltInRole]::Administrator)
}

# Runs $Command as an administrator: directly when elevated, otherwise in an elevated copy of this PowerShell, so Windows
# asks once for approval. Returns $true when it ran without error.
function Invoke-TuttiElevated([string]$Command) {
    if (Test-TuttiElevated) {
        try { Invoke-Expression $Command; return $true } catch { return $false }
    }
    $wrapped = "`$ErrorActionPreference = 'Stop'; try { $Command; exit 0 } catch { exit 1 }"
    $encoded = [Convert]::ToBase64String([System.Text.Encoding]::Unicode.GetBytes($wrapped))
    try {
        $process = Start-Process -FilePath ([Environment]::ProcessPath) -Verb RunAs -Wait -PassThru -WindowStyle Hidden `
            -ArgumentList @('-NoProfile', '-NonInteractive', '-EncodedCommand', $encoded)
        return $process.ExitCode -eq 0
    } catch {
        return $false # the user declined, or elevation is not available
    }
}

function Install-TuttiFirewallRule {
    param([Parameter(Mandatory)][string]$NodePath)
    $command = Get-TuttiFirewallCommand -NodePath $NodePath
    if (Invoke-TuttiElevated $command) {
        Write-Output "Windows Firewall lets other computers on this network reach Tutti (rule '$TuttiFirewallRuleName')."
    } else {
        Write-Warning ("Windows Firewall was not changed, so other computers can't reach Tutti yet. " +
            "Run this in PowerShell as an administrator:`n$command")
    }
}

function Uninstall-TuttiFirewallRule {
    if (-not (Get-NetFirewallRule -DisplayName $TuttiFirewallRuleName -ErrorAction SilentlyContinue)) { return }
    $command = "Remove-NetFirewallRule -DisplayName $(ConvertTo-TuttiPowerShellLiteral $TuttiFirewallRuleName)"
    if (-not (Invoke-TuttiElevated $command)) {
        Write-Warning "The Windows Firewall rule '$TuttiFirewallRuleName' is still there. Run this in PowerShell as an administrator:`n$command"
    }
}

# The tutti command (L2-079): the installer's folder holds tutti.exe, so the folder goes on the user's PATH.
#
#   Add-TuttiCommandPath -AppDir <dir>      -> adds <dir> to the user's PATH once; new terminals find tutti
#   Remove-TuttiCommandPath -AppDir <dir>   -> takes it out again, leaving every other entry as it was

# Defined only when no one has defined them yet, so the installer's tests can stand in for the real user PATH.
if (-not (Get-Command Get-TuttiUserPath -CommandType Function -ErrorAction SilentlyContinue)) {
    function global:Get-TuttiUserPath { [Environment]::GetEnvironmentVariable('Path', 'User') }
}
# Setting a user variable this way also tells Windows (WM_SETTINGCHANGE), so terminals opened afterwards see it.
if (-not (Get-Command Set-TuttiUserPath -CommandType Function -ErrorAction SilentlyContinue)) {
    function global:Set-TuttiUserPath([string]$Value) { [Environment]::SetEnvironmentVariable('Path', $Value, 'User') }
}

function Get-TuttiPathEntries([string]$Path) { @(($Path -split ';') | Where-Object { $_ -ne '' }) }

function Test-TuttiSamePath([string]$A, [string]$B) {
    [string]::Equals($A.TrimEnd('\'), $B.TrimEnd('\'), [StringComparison]::OrdinalIgnoreCase)
}

function Add-TuttiCommandPath {
    param([Parameter(Mandatory)][string]$AppDir)
    $entries = Get-TuttiPathEntries (Get-TuttiUserPath)
    if (@($entries | Where-Object { Test-TuttiSamePath $_ $AppDir }).Count -gt 0) { return }
    Set-TuttiUserPath ((@($entries) + $AppDir) -join ';')
    Write-Output "Open a new terminal and run tutti --version to check the tutti command."
}

function Remove-TuttiCommandPath {
    param([Parameter(Mandatory)][string]$AppDir)
    $entries = Get-TuttiPathEntries (Get-TuttiUserPath)
    $kept = @($entries | Where-Object { -not (Test-TuttiSamePath $_ $AppDir) })
    if ($kept.Count -ne $entries.Count) { Set-TuttiUserPath ($kept -join ';') }
}
