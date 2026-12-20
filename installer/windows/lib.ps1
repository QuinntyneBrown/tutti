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

function Uninstall-TuttiTask {
    # Ask the tray to quit first, so the node runs its graceful stop (up to 60 s) instead of being ended with the task.
    $quit = $null
    if ([System.Threading.EventWaitHandle]::TryOpenExisting('Local\Tutti.Tray.Quit', [ref]$quit)) {
        $quit.Set() | Out-Null
        $quit.Dispose()
        Get-Process -Name 'Tutti.Tray' -ErrorAction SilentlyContinue | Wait-Process -Timeout 70 -ErrorAction SilentlyContinue
    }
    if (Get-ScheduledTask -TaskName $TuttiTaskName -ErrorAction SilentlyContinue) {
        Stop-ScheduledTask -TaskName $TuttiTaskName
        Unregister-ScheduledTask -TaskName $TuttiTaskName -Confirm:$false
    }
    Write-Output "Tutti is removed. Your data stays in $env:LOCALAPPDATA\Tutti."
}
