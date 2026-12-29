# Per-user logon task, firewall, local HTTPS and PATH helpers for the Tutti node on Windows (L2-031, L2-041, L2-058).
# Dot-source this file; it defines functions only.
#
#   Get-TuttiTaskXml -TrayPath <exe> -UserId <DOMAIN\user>   -> the task definition
#   Install-TuttiTask -AppDir <dir>                          -> registers and starts the task, waits for the node to answer
#   Uninstall-TuttiTask                                      -> quits the tray gracefully, stops and removes the task
#   Ensure-TuttiLocalCert -TlsDir <dir> -HostName <host>     -> creates local CA once and server certificate (<= 825 days)
#   Resolve-TuttiGatewayBindAddress -AppDir <dir>            -> keeps a free 127.x.x.x address for gateway ports 443 and 80
#   Install-TuttiGatewayFiles / Write-TuttiGatewayConfig     -> stages scripts/lib/gateway.mjs and gateway.json for Tutti.Tray
#   Install-TuttiElevatedSetup / Uninstall-TuttiElevatedSetup -> runs firewall, hosts and Root CA trust in one elevated step

$TuttiTaskName = 'Tutti Node'
$TuttiFirewallRuleName = 'Tutti mesh'
$TuttiHostsMarker = '# Added by Tutti'

function ConvertTo-TuttiXmlText([string]$Value) {
    [System.Security.SecurityElement]::Escape($Value)
}

function Get-TuttiDataDir {
    if ($env:TUTTI_DATA_DIR) { return $env:TUTTI_DATA_DIR }
    if ($env:LOCALAPPDATA) { return Join-Path $env:LOCALAPPDATA 'Tutti' }
    Join-Path $HOME '.local/share/tutti'
}

if (-not (Get-Command Get-TuttiCurrentUser -CommandType Function -ErrorAction SilentlyContinue)) {
    function global:Get-TuttiCurrentUser { [System.Security.Principal.WindowsIdentity]::GetCurrent().Name }
}

if (-not (Get-Command Get-TuttiHostsPath -CommandType Function -ErrorAction SilentlyContinue)) {
    function global:Get-TuttiHostsPath {
        if ($env:TUTTI_HOSTS_FILE) { return $env:TUTTI_HOSTS_FILE }
        $sysRoot = if ($env:SystemRoot) { $env:SystemRoot } else { 'C:\Windows' }
        Join-Path $sysRoot 'System32\drivers\etc\hosts'
    }
}

if (-not (Get-Command Get-TuttiNodePath -CommandType Function -ErrorAction SilentlyContinue)) {
    function global:Get-TuttiNodePath {
        $cmd = Get-Command node -ErrorAction SilentlyContinue
        if ($cmd) { return $cmd.Source }
        $null
    }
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

function Get-TuttiPort {
    param([int]$Port = 0)
    if ($Port -gt 0 -and $Port -lt 65536) { return $Port }
    $configured = 0
    if ([int]::TryParse($env:Tutti__Web__Port, [ref]$configured) -and $configured -gt 0 -and $configured -lt 65536) { return $configured }
    7700
}

function Get-TuttiAddress {
    param([int]$Port = 0)
    "http://localhost:$(Get-TuttiPort -Port $Port)"
}

function Install-TuttiTask {
    param([Parameter(Mandatory)][string]$AppDir, [int]$Port = 0)
    foreach ($exe in 'Tutti.Tray.exe', 'Tutti.Node.exe') {
        if (-not (Test-Path (Join-Path $AppDir $exe))) { throw "No $exe in $AppDir" }
    }
    $tray = Join-Path (Resolve-Path $AppDir).Path 'Tutti.Tray.exe'
    $user = Get-TuttiCurrentUser
    Register-ScheduledTask -TaskName $TuttiTaskName -Xml (Get-TuttiTaskXml -TrayPath $tray -UserId $user) -Force | Out-Null
    Start-ScheduledTask -TaskName $TuttiTaskName

    $address = Get-TuttiAddress -Port $Port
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
    throw "The task started, but the node did not answer at $address within $timeout s. See $(Get-TuttiDataDir)\tray.log"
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
    Write-Output "Tutti is removed. Your data stays in $(Get-TuttiDataDir)."
}

# L2-279: waits until the node runs no job and takes no new one, so an update doesn't stop hours of work. The folder "update"
# in the data folder is shared with the node; see UpdateWatch.cs for its files. Returns $false when the wait
# (TUTTI_UPDATE_WAIT seconds, default 4 hours) ran out and the installed version should stay.
function Wait-TuttiJobs {
    param([Parameter(Mandatory)][string]$Version, [switch]$Force, [datetime]$Until = [datetime]::MaxValue)
    if ($Force) { return $true }
    $dir = Join-Path (Get-TuttiDataDir) 'update'
    $request = Join-Path $dir 'request'; $status = Join-Path $dir 'status'; $now = Join-Path $dir 'now'
    # Only a node from this version on writes its process here; without one there is nothing to wait for.
    $node = Get-Content -LiteralPath (Join-Path $dir 'node') -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $node -or -not (Get-Process -Id $node -ErrorAction SilentlyContinue)) { return $true }
    $wait = if ($env:TUTTI_UPDATE_WAIT) { [int]$env:TUTTI_UPDATE_WAIT } else { 14400 }
    $answer = if ($env:TUTTI_UPDATE_ANSWER) { [int]$env:TUTTI_UPDATE_ANSWER } else { 20 }
    $started = Get-Date
    if ($Until -eq [datetime]::MaxValue) { $Until = $started.AddSeconds($wait) }
    Remove-Item -LiteralPath $status -Force -ErrorAction SilentlyContinue
    $said = ''
    while ($true) {
        Set-Content -LiteralPath $request -Value "drain $Version" # written again each time, so the node sees it is still wanted
        if (Test-Path -LiteralPath $now) { Remove-Item -LiteralPath $now -Force; return $true }
        if (-not (Get-Process -Id $node -ErrorAction SilentlyContinue)) { return $true }
        $line = Get-Content -LiteralPath $status -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($line -match ('^' + [regex]::Escape($Version) + ' (\d+)$')) {
            $left = $Matches[1]
            if ($left -eq '0') { return $true }
            if ($left -ne $said) { Write-Host "Tutti $Version waits for $left running job(s) to finish. Run again with -Force to install it now."; $said = $left }
        } elseif (-not $said -and ((Get-Date) - $started).TotalSeconds -ge $answer) {
            Write-Warning 'The running Tutti did not answer, so it is restarted now.'
            return $true
        }
        if ((Get-Date) -ge $Until) {
            Write-Warning 'Jobs are still running, so the installed Tutti stays as it is.'
            return $false
        }
        Start-Sleep -Seconds 2
    }
}

function Get-TuttiRepoVersion([string]$Repo) {
    $file = Join-Path $Repo 'VERSION'
    if (Test-Path -LiteralPath $file) { (Get-Content -LiteralPath $file -Raw).Trim() } else { 'unknown' }
}

function Stop-TuttiWait {
    $dir = Join-Path (Get-TuttiDataDir) 'update'
    Remove-Item -LiteralPath (Join-Path $dir 'request'), (Join-Path $dir 'status') -Force -ErrorAction SilentlyContinue
}

# The inbound Windows Firewall rule for the mesh (L2-031 AC4, L2-010). Without it a Public network drops the other nodes'
# announcements, and Windows never shows its "Allow access?" prompt for a node started by a task.
#
#   Get-TuttiFirewallCommand -NodePath <exe>   -> the command that replaces the rule
#   Install-TuttiFirewallRule -NodePath <exe>  -> runs it, asking for approval when not elevated; warns if declined
#   Uninstall-TuttiFirewallRule                -> removes the rule, asking for approval only if there is one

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

if (-not (Get-Command Test-TuttiElevated -CommandType Function -ErrorAction SilentlyContinue)) {
    function Test-TuttiElevated {
        ([System.Security.Principal.WindowsPrincipal][System.Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
            [System.Security.Principal.WindowsBuiltInRole]::Administrator)
    }
}

# Runs $Command as an administrator: directly when elevated, otherwise in an elevated copy of this PowerShell, so Windows
# asks once for approval. Returns $true when it ran without error.
function Invoke-TuttiElevated([string]$Command) {
    if (Test-TuttiElevated) {
        try { Invoke-Expression $Command; return $true } catch { return $false }
    }
    $wrapped = "`$ErrorActionPreference = 'Stop'; try { $Command; exit 0 } catch { exit 1 }"
    $encoded = [Convert]::ToBase64String([System.Text.Encoding]::Unicode.GetBytes($wrapped))
    $psExe = if ([Environment]::ProcessPath) { [Environment]::ProcessPath } else { (Get-Process -Id $PID).Path }
    try {
        $process = Start-Process -FilePath $psExe -Verb RunAs -Wait -PassThru -WindowStyle Hidden `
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

# Local HTTPS at https://tutti.local (L2-058 AC6-AC7): local CA and server certificate via .NET cryptography (no openssl
# dependency), gateway files and gateway.json for Tutti.Tray, marked hosts file entry, and LocalMachine\Root CA trust.

function ConvertTo-TuttiPem {
    param([Parameter(Mandatory)][string]$Label, [Parameter(Mandatory)][byte[]]$Bytes)
    $b64 = [Convert]::ToBase64String($Bytes, [Base64FormattingOptions]::InsertLineBreaks)
    "-----BEGIN $Label-----`n$b64`n-----END $Label-----`n"
}

function Add-TuttiDerLength {
    param([AllowEmptyCollection()][System.Collections.Generic.List[byte]]$Target, [int]$Length)
    if ($Length -lt 128) { $Target.Add([byte]$Length); return }
    $bytes = New-Object System.Collections.Generic.List[byte]
    $n = $Length
    while ($n -gt 0) {
        $bytes.Insert(0, [byte]($n -band 0xFF))
        $n = $n -shr 8
    }
    $Target.Add([byte](0x80 -bor $bytes.Count))
    $Target.AddRange($bytes)
}

function Add-TuttiDerInteger {
    param([AllowEmptyCollection()][System.Collections.Generic.List[byte]]$Target, [byte[]]$Value)
    $start = 0
    while ($start -lt ($Value.Length - 1) -and $Value[$start] -eq 0) { $start++ }
    $slice = New-Object System.Collections.Generic.List[byte]
    if ($Value[$start] -ge 0x80) { $slice.Add(0) }
    for ($i = $start; $i -lt $Value.Length; $i++) { $slice.Add($Value[$i]) }
    $Target.Add(0x02)
    Add-TuttiDerLength -Target $Target -Length $slice.Count
    $Target.AddRange($slice)
}

function New-TuttiRsa2048 {
    if ([System.Security.Cryptography.RSA].GetMethod('Create', [type[]]@([int]))) {
        return [System.Security.Cryptography.RSA]::Create(2048)
    }
    # Windows PowerShell 5.1 (.NET Framework 4.8): RSA.Create(int) does not exist, and RSACng needs AllowPlaintextExport.
    $params = New-Object System.Security.Cryptography.CngKeyCreationParameters
    $params.ExportPolicy = [System.Security.Cryptography.CngExportPolicies]::AllowPlaintextExport
    $params.Parameters.Add((New-Object System.Security.Cryptography.CngProperty(
        'Length', [BitConverter]::GetBytes([int]2048), [System.Security.Cryptography.CngPropertyOptions]::None)))
    $cng = [System.Security.Cryptography.CngKey]::Create([System.Security.Cryptography.CngAlgorithm]::Rsa, $null, $params)
    New-Object System.Security.Cryptography.RSACng($cng)
}

function ConvertTo-TuttiRsaPkcs1Pem {
    param([Parameter(Mandatory)][System.Security.Cryptography.RSA]$Rsa)
    $p = $Rsa.ExportParameters($true)
    $body = New-Object System.Collections.Generic.List[byte]
    Add-TuttiDerInteger -Target $body -Value ([byte[]]@(0))
    Add-TuttiDerInteger -Target $body -Value $p.Modulus
    Add-TuttiDerInteger -Target $body -Value $p.Exponent
    Add-TuttiDerInteger -Target $body -Value $p.D
    Add-TuttiDerInteger -Target $body -Value $p.P
    Add-TuttiDerInteger -Target $body -Value $p.Q
    Add-TuttiDerInteger -Target $body -Value $p.DP
    Add-TuttiDerInteger -Target $body -Value $p.DQ
    Add-TuttiDerInteger -Target $body -Value $p.InverseQ
    $seq = New-Object System.Collections.Generic.List[byte]
    $seq.Add(0x30)
    Add-TuttiDerLength -Target $seq -Length $body.Count
    $seq.AddRange($body)
    ConvertTo-TuttiPem -Label 'RSA PRIVATE KEY' -Bytes ([byte[]]$seq.ToArray())
}

function ConvertTo-TuttiRsaKeyPem {
    param([Parameter(Mandatory)][System.Security.Cryptography.RSA]$Rsa)
    if ($Rsa.PSObject.Methods['ExportPkcs8PrivateKeyPem']) {
        return ($Rsa.ExportPkcs8PrivateKeyPem().TrimEnd("`r", "`n") + "`n")
    }
    ConvertTo-TuttiRsaPkcs1Pem -Rsa $Rsa
}

function Write-TuttiUtf8Atomic {
    param([Parameter(Mandatory)][string]$Path, [Parameter(Mandatory)][string]$Content)
    $tmp = "$Path.tmp.$PID"
    $utf8 = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($tmp, $Content, $utf8)
    Move-Item -LiteralPath $tmp -Destination $Path -Force
}

function Test-TuttiLeafCertificateValid {
    param(
        [Parameter(Mandatory)][string]$LeafCertPath,
        [Parameter(Mandatory)][string]$LeafKeyPath,
        [Parameter(Mandatory)][string]$CaCertPath,
        [Parameter(Mandatory)][string]$HostName,
        [int]$RenewBeforeDays = 30
    )
    if (-not ((Test-Path -LiteralPath $LeafCertPath) -and (Test-Path -LiteralPath $LeafKeyPath) -and (Test-Path -LiteralPath $CaCertPath))) {
        return $false
    }
    $leaf = $null
    $ca = $null
    try {
        $leaf = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new([string]$LeafCertPath)
        $ca = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new([string]$CaCertPath)
        if ($leaf.NotAfter.ToUniversalTime() -le [DateTime]::UtcNow.AddDays($RenewBeforeDays)) { return $false }
        if ($leaf.Issuer -ne $ca.Subject) { return $false }
        $sanExt = $leaf.Extensions | Where-Object { $_.Oid.Value -eq '2.5.29.17' } | Select-Object -First 1
        if (-not $sanExt) { return $false }
        $formatted = $sanExt.Format($false)
        $escaped = [regex]::Escape($HostName)
        return $formatted -match "(?:DNS Name=|DNS:)$escaped(?:\s|,|$)"
    } catch {
        return $false
    } finally {
        if ($leaf) { $leaf.Dispose() }
        if ($ca) { $ca.Dispose() }
    }
}

function Ensure-TuttiLocalCert {
    param(
        [Parameter(Mandatory)][string]$TlsDir,
        [string]$HostName = 'tutti.local',
        [int]$LeafDays = 825,
        [int]$RenewBeforeDays = 30,
        [switch]$ForceLeaf
    )
    New-Item -ItemType Directory -Path $TlsDir -Force | Out-Null
    $caCertPath = Join-Path $TlsDir 'ca.pem'
    $caKeyPath = Join-Path $TlsDir 'ca-key.pem'
    $caPfxPath = Join-Path $TlsDir 'ca.pfx'
    $leafCertPath = Join-Path $TlsDir "$HostName.pem"
    $leafKeyPath = Join-Path $TlsDir "$HostName-key.pem"

    $caWithKey = $null
    $caKeyToDispose = $null
    try {
        $haveCa = (Test-Path -LiteralPath $caCertPath) -and (Test-Path -LiteralPath $caKeyPath)
        if ($haveCa) {
            try {
                if ([System.Security.Cryptography.X509Certificates.X509Certificate2].GetMethod('CreateFromPemFile', [type[]]@([string], [string]))) {
                    $caWithKey = [System.Security.Cryptography.X509Certificates.X509Certificate2]::CreateFromPemFile($caCertPath, $caKeyPath)
                } elseif (Test-Path -LiteralPath $caPfxPath) {
                    $caWithKey = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2(
                        $caPfxPath, '', [System.Security.Cryptography.X509Certificates.X509KeyStorageFlags]::Exportable)
                }
            } catch {
                $caWithKey = $null
            }
        }

        if (-not $caWithKey) {
            # A new CA invalidates any previously issued server certificate.
            Remove-Item -LiteralPath $leafCertPath, $leafKeyPath, $caPfxPath -ErrorAction SilentlyContinue
            $caKeyToDispose = New-TuttiRsa2048
            $owner = if ($env:USERNAME) { $env:USERNAME } elseif ($env:USER) { $env:USER } else { 'local' }
            $caReq = [System.Security.Cryptography.X509Certificates.CertificateRequest]::new(
                "CN=Tutti Local CA ($owner)",
                $caKeyToDispose,
                [System.Security.Cryptography.HashAlgorithmName]::SHA256,
                [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
            $caReq.CertificateExtensions.Add(
                [System.Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($true, $false, 0, $true))
            $caReq.CertificateExtensions.Add(
                [System.Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new(
                    [System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyCertSign -bor
                    [System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::CrlSign, $true))
            $caReq.CertificateExtensions.Add(
                [System.Security.Cryptography.X509Certificates.X509SubjectKeyIdentifierExtension]::new($caReq.PublicKey, $false))
            $now = [DateTimeOffset]::UtcNow
            $caWithKey = $caReq.CreateSelfSigned($now.AddMinutes(-5), $now.AddDays(3650))

            $caPem = ConvertTo-TuttiPem -Label 'CERTIFICATE' -Bytes $caWithKey.RawData
            $caKeyPem = ConvertTo-TuttiRsaKeyPem -Rsa $caKeyToDispose
            Write-TuttiUtf8Atomic -Path $caCertPath -Content $caPem
            Write-TuttiUtf8Atomic -Path $caKeyPath -Content $caKeyPem
            [System.IO.File]::WriteAllBytes($caPfxPath, $caWithKey.Export([System.Security.Cryptography.X509Certificates.X509ContentType]::Pfx, ''))
        }

        if (-not $ForceLeaf -and (Test-TuttiLeafCertificateValid -LeafCertPath $leafCertPath -LeafKeyPath $leafKeyPath -CaCertPath $caCertPath -HostName $HostName -RenewBeforeDays $RenewBeforeDays)) {
            return
        }

        $leafKey = New-TuttiRsa2048
        $leafCert = $null
        try {
            $leafReq = [System.Security.Cryptography.X509Certificates.CertificateRequest]::new(
                "CN=$HostName",
                $leafKey,
                [System.Security.Cryptography.HashAlgorithmName]::SHA256,
                [System.Security.Cryptography.RSASignaturePadding]::Pkcs1)
            $leafReq.CertificateExtensions.Add(
                [System.Security.Cryptography.X509Certificates.X509BasicConstraintsExtension]::new($false, $false, 0, $false))
            $leafReq.CertificateExtensions.Add(
                [System.Security.Cryptography.X509Certificates.X509KeyUsageExtension]::new(
                    [System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::DigitalSignature -bor
                    [System.Security.Cryptography.X509Certificates.X509KeyUsageFlags]::KeyEncipherment, $true))
            $eku = [System.Security.Cryptography.OidCollection]::new()
            [void]$eku.Add([System.Security.Cryptography.Oid]::new('1.3.6.1.5.5.7.3.1', 'Server Authentication'))
            $leafReq.CertificateExtensions.Add(
                [System.Security.Cryptography.X509Certificates.X509EnhancedKeyUsageExtension]::new($eku, $false))
            $san = [System.Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder]::new()
            $san.AddDnsName($HostName)
            $leafReq.CertificateExtensions.Add($san.Build())

            $serial = New-Object byte[] 16
            $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
            try { $rng.GetBytes($serial) } finally { $rng.Dispose() }
            $serial[0] = $serial[0] -band 0x7F
            if ($serial[0] -eq 0) { $serial[0] = 1 }

            $now = [DateTimeOffset]::UtcNow
            $notAfter = $now.AddDays($LeafDays)
            if ($notAfter -gt $caWithKey.NotAfter.ToUniversalTime()) { $notAfter = $caWithKey.NotAfter.ToUniversalTime() }
            $leafCert = $leafReq.Create($caWithKey, $now.AddMinutes(-5), $notAfter, $serial)

            $leafPem = ConvertTo-TuttiPem -Label 'CERTIFICATE' -Bytes $leafCert.RawData
            $leafKeyPem = ConvertTo-TuttiRsaKeyPem -Rsa $leafKey
            Write-TuttiUtf8Atomic -Path $leafKeyPath -Content $leafKeyPem
            Write-TuttiUtf8Atomic -Path $leafCertPath -Content $leafPem
        } finally {
            if ($leafCert) { $leafCert.Dispose() }
            $leafKey.Dispose()
        }
    } finally {
        if ($caWithKey) { $caWithKey.Dispose() }
        if ($caKeyToDispose) { $caKeyToDispose.Dispose() }
    }
}

function Test-TuttiLoopbackIpv4 {
    param([AllowEmptyString()][AllowNull()][string]$Address)
    if ([string]::IsNullOrWhiteSpace($Address)) { return $false }
    $trimmed = $Address.Trim()
    $ip = $null
    if (-not [System.Net.IPAddress]::TryParse($trimmed, [ref]$ip)) { return $false }
    if ($ip.AddressFamily -ne [System.Net.Sockets.AddressFamily]::InterNetwork) { return $false }
    if ($ip.ToString() -ne $trimmed) { return $false }
    $bytes = $ip.GetAddressBytes()
    if ($bytes[0] -ne 127) { return $false }
    if ($bytes[1] -eq 0 -and $bytes[2] -eq 0 -and $bytes[3] -eq 0) { return $false }
    if ($bytes[1] -eq 255 -and $bytes[2] -eq 255 -and $bytes[3] -eq 255) { return $false }
    return $true
}

function Test-TuttiGatewayProcess {
    param(
        [AllowEmptyString()][AllowNull()][string]$ProcessName,
        [AllowEmptyString()][AllowNull()][string]$CommandLine,
        [AllowEmptyString()][AllowNull()][string]$ParentName = ''
    )
    if ($ProcessName -notmatch '^(?i)node(?:\.exe)?$') { return $false }
    if ($ParentName -match '^(?i)Tutti\.Tray(?:\.exe)?$') { return $true }
    if ($CommandLine -match '(?i)gateway[\\/](?:gateway|start)\.mjs\b') { return $true }
    return $false
}

function Test-TuttiGatewayPortOwnedByTutti {
    param([Parameter(Mandatory)][string]$BindAddress, [Parameter(Mandatory)][int]$Port)
    if (-not (Get-Command Get-NetTCPConnection -ErrorAction SilentlyContinue)) { return $false }
    if (-not (Get-Command Get-CimInstance -ErrorAction SilentlyContinue)) { return $false }
    try {
        $conns = @(Get-NetTCPConnection -State Listen -LocalPort $Port -ErrorAction SilentlyContinue |
            Where-Object { $_.LocalAddress -eq $BindAddress -or $_.LocalAddress -eq '0.0.0.0' })
        if ($conns.Count -eq 0) { return $false }
        foreach ($conn in $conns) {
            $proc = Get-CimInstance Win32_Process -Filter "ProcessId=$($conn.OwningProcess)" -ErrorAction SilentlyContinue
            if (-not $proc) { return $false }
            $parentName = ''
            if ($proc.ParentProcessId) {
                $parent = Get-CimInstance Win32_Process -Filter "ProcessId=$($proc.ParentProcessId)" -ErrorAction SilentlyContinue
                if ($parent) { $parentName = [string]$parent.Name }
            }
            if (-not (Test-TuttiGatewayProcess -ProcessName ([string]$proc.Name) -CommandLine ([string]$proc.CommandLine) -ParentName $parentName)) {
                return $false
            }
        }
        return $true
    } catch {
        return $false
    }
}

if (-not (Get-Command Test-TuttiGatewayBindAvailable -CommandType Function -ErrorAction SilentlyContinue)) {
    function global:Test-TuttiGatewayBindAvailable {
        param([Parameter(Mandatory)][string]$BindAddress, [int[]]$Ports = @(443, 80))
        if (-not (Test-TuttiLoopbackIpv4 $BindAddress)) { return $false }
        $ip = [System.Net.IPAddress]::Parse($BindAddress.Trim())
        foreach ($port in $Ports) {
            $listener = [System.Net.Sockets.TcpListener]::new($ip, $port)
            $listener.ExclusiveAddressUse = $true
            try {
                $listener.Start()
                $listener.Stop()
            } catch {
                try { $listener.Stop() } catch { }
                if (-not (Test-TuttiGatewayPortOwnedByTutti -BindAddress $BindAddress.Trim() -Port $port)) {
                    return $false
                }
            }
        }
        return $true
    }
}

function Get-TuttiExistingGatewayBindAddress {
    param([Parameter(Mandatory)][string]$ConfigPath)
    if (-not (Test-Path -LiteralPath $ConfigPath)) { return $null }
    try {
        $cfg = Get-Content -LiteralPath $ConfigPath -Raw -ErrorAction Stop | ConvertFrom-Json -ErrorAction Stop
        $addr = [string]$cfg.bindAddress
        if (Test-TuttiLoopbackIpv4 $addr) { return $addr.Trim() }
    } catch { }
    return $null
}

function Resolve-TuttiGatewayBindAddress {
    [CmdletBinding()]
    param(
        [string]$AppDir = '',
        [string]$ConfigPath = '',
        [int]$HttpsPort = 443,
        [int]$HttpPort = 80,
        [string[]]$Candidates = @('127.0.0.1', '127.77.0.1')
    )
    $ordered = New-Object System.Collections.Generic.List[string]
    $cfgPath = if ($ConfigPath) { $ConfigPath } elseif ($AppDir) { Join-Path $AppDir 'gateway\gateway.json' } else { '' }
    if ($cfgPath) {
        $existing = Get-TuttiExistingGatewayBindAddress -ConfigPath $cfgPath
        if ($existing -and -not $ordered.Contains($existing)) { $ordered.Add($existing) }
    }
    foreach ($candidate in $Candidates) {
        if ((Test-TuttiLoopbackIpv4 $candidate) -and -not $ordered.Contains($candidate.Trim())) {
            $ordered.Add($candidate.Trim())
        }
    }
    if ($ordered.Count -eq 0) { $ordered.Add('127.0.0.1') }

    foreach ($addr in $ordered) {
        if (Test-TuttiGatewayBindAvailable -BindAddress $addr -Ports @($HttpsPort, $HttpPort)) {
            return $addr
        }
    }
    Write-Warning "Ports $HttpsPort and $HttpPort are in use on $($ordered -join ' and '), so the local gateway will keep 127.0.0.1 and may not start until those ports are free."
    return '127.0.0.1'
}

function Update-TuttiHostsLines {
    param(
        [AllowEmptyCollection()][string[]]$Lines = @(),
        [Parameter(Mandatory)][string]$HostName,
        [string]$BindAddress = '127.0.0.1'
    )
    $escapedHost = [regex]::Escape($HostName)
    $escapedBind = [regex]::Escape($BindAddress)
    $kept = @($Lines | Where-Object { $_ -notmatch [regex]::Escape($TuttiHostsMarker) })
    $alreadyPresent = @($kept | Where-Object { $_ -match "^\s*$escapedBind\s+(?:.*\s)?$escapedHost(?:\s|#|$)" }).Count -gt 0
    if ($alreadyPresent) { return ,$kept }
    return ,(@($kept) + "$BindAddress $HostName $TuttiHostsMarker")
}

function Remove-TuttiHostsLines {
    param([AllowEmptyCollection()][string[]]$Lines = @())
    return ,@($Lines | Where-Object { $_ -notmatch [regex]::Escape($TuttiHostsMarker) })
}

function Test-TuttiHostsHasEntry {
    param(
        [Parameter(Mandatory)][string]$HostsPath,
        [Parameter(Mandatory)][string]$HostName,
        [string]$BindAddress = '127.0.0.1'
    )
    if (-not (Test-Path -LiteralPath $HostsPath)) { return $false }
    $escapedHost = [regex]::Escape($HostName)
    $escapedBind = [regex]::Escape($BindAddress)
    $markerPattern = [regex]::Escape($TuttiHostsMarker)
    $entryPattern = "^\s*$escapedBind\s+(?:.*\s)?$escapedHost(?:\s|#|$)"
    $lines = @(Get-Content -LiteralPath $HostsPath -ErrorAction SilentlyContinue)
    $marked = @($lines | Where-Object { $_ -match $markerPattern })
    $unmarked = @($lines | Where-Object { $_ -notmatch $markerPattern })
    if (@($unmarked | Where-Object { $_ -match $entryPattern }).Count -gt 0) {
        return $marked.Count -eq 0
    }
    return ($marked.Count -gt 0) -and (@($marked | Where-Object { $_ -notmatch $entryPattern }).Count -eq 0)
}

function Test-TuttiHostsHasMarker {
    param([Parameter(Mandatory)][string]$HostsPath)
    if (-not (Test-Path -LiteralPath $HostsPath)) { return $false }
    $lines = Get-Content -LiteralPath $HostsPath -ErrorAction SilentlyContinue
    @($lines | Where-Object { $_ -match [regex]::Escape($TuttiHostsMarker) }).Count -gt 0
}

if (-not (Get-Command Test-TuttiCaTrusted -CommandType Function -ErrorAction SilentlyContinue)) {
    function global:Test-TuttiCaTrusted([string]$CaCertPath) {
        if (-not (Test-Path -LiteralPath $CaCertPath)) { return $false }
        $cert = $null
        try {
            $cert = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new([string]$CaCertPath)
            foreach ($location in [System.Security.Cryptography.X509Certificates.StoreLocation]::LocalMachine, [System.Security.Cryptography.X509Certificates.StoreLocation]::CurrentUser) {
                $store = New-Object System.Security.Cryptography.X509Certificates.X509Store([System.Security.Cryptography.X509Certificates.StoreName]::Root, $location)
                try {
                    $store.Open([System.Security.Cryptography.X509Certificates.OpenFlags]::ReadOnly)
                    if ($store.Certificates.Find([System.Security.Cryptography.X509Certificates.X509FindType]::FindByThumbprint, $cert.Thumbprint, $false).Count -gt 0) {
                        return $true
                    }
                } finally { $store.Close() }
            }
            return $false
        } catch {
            return $false
        } finally {
            if ($cert) { $cert.Dispose() }
        }
    }
}

function Get-TuttiHostsCommand {
    param(
        [Parameter(Mandatory)][string]$HostName,
        [string]$HostsPath = (Get-TuttiHostsPath),
        [string]$BindAddress = '127.0.0.1'
    )
    $p = ConvertTo-TuttiPowerShellLiteral $HostsPath
    $entry = ConvertTo-TuttiPowerShellLiteral "$BindAddress $HostName $TuttiHostsMarker"
    $marker = ConvertTo-TuttiPowerShellLiteral $TuttiHostsMarker
    $pattern = ConvertTo-TuttiPowerShellLiteral "^\s*$([regex]::Escape($BindAddress))\s+(?:.*\s)?$([regex]::Escape($HostName))(?:\s|#|$)"
    "`$p = $p; `$lines = if (Test-Path -LiteralPath `$p) { @(Get-Content -LiteralPath `$p) } else { @() }; " +
    "`$lines = @(`$lines | Where-Object { `$_ -notmatch [regex]::Escape($marker) }); " +
    "if (@(`$lines | Where-Object { `$_ -match $pattern }).Count -eq 0) { `$lines += $entry }; " +
    "Set-Content -LiteralPath `$p -Value `$lines -Encoding ASCII; " +
    "if (Get-Command ipconfig -ErrorAction SilentlyContinue) { ipconfig /flushdns | Out-Null }"
}

function Get-TuttiRemoveHostsCommand {
    param([string]$HostsPath = (Get-TuttiHostsPath))
    $p = ConvertTo-TuttiPowerShellLiteral $HostsPath
    $marker = ConvertTo-TuttiPowerShellLiteral $TuttiHostsMarker
    "`$p = $p; if (Test-Path -LiteralPath `$p) { `$lines = @(Get-Content -LiteralPath `$p | Where-Object { `$_ -notmatch [regex]::Escape($marker) }); Set-Content -LiteralPath `$p -Value `$lines -Encoding ASCII }"
}

function Get-TuttiTrustCaCommand {
    param([Parameter(Mandatory)][string]$CaCertPath)
    $p = ConvertTo-TuttiPowerShellLiteral $CaCertPath
    "`$c = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new([string]$p); " +
    "`$s = New-Object System.Security.Cryptography.X509Certificates.X509Store([System.Security.Cryptography.X509Certificates.StoreName]::Root, [System.Security.Cryptography.X509Certificates.StoreLocation]::LocalMachine); " +
    "try { `$s.Open([System.Security.Cryptography.X509Certificates.OpenFlags]::ReadWrite); if (`$s.Certificates.Find([System.Security.Cryptography.X509Certificates.X509FindType]::FindByThumbprint, `$c.Thumbprint, `$false).Count -eq 0) { `$s.Add(`$c) } } finally { `$s.Close(); `$c.Dispose() }"
}

function Install-TuttiGatewayFiles {
    param([Parameter(Mandatory)][string]$RepoRoot, [Parameter(Mandatory)][string]$AppDir)
    $gwDir = Join-Path $AppDir 'gateway'
    New-Item -ItemType Directory -Path $gwDir -Force | Out-Null
    $libDir = Join-Path $RepoRoot 'scripts/lib'
    foreach ($file in 'gateway.mjs', 'issues-viewer-handler.mjs', 'network-cert.mjs', 'home-network.mjs') {
        $src = Join-Path $libDir $file
        if (Test-Path -LiteralPath $src) {
            Copy-Item -LiteralPath $src -Destination (Join-Path $gwDir $file) -Force
        }
    }
    Test-Path -LiteralPath (Join-Path $gwDir 'gateway.mjs')
}

function Write-TuttiGatewayConfig {
    param(
        [Parameter(Mandatory)][string]$AppDir,
        [Parameter(Mandatory)][string]$TlsDir,
        [Parameter(Mandatory)][string]$DataDir,
        [string]$HostName = 'tutti.local',
        [int]$Port = 7700,
        [Parameter(Mandatory)][string]$NodePath,
        [string]$BindAddress = '127.0.0.1'
    )
    if (-not (Test-TuttiLoopbackIpv4 $BindAddress)) {
        throw "Gateway bind address must be a loopback IPv4 address: $BindAddress"
    }
    $gwDir = Join-Path $AppDir 'gateway'
    New-Item -ItemType Directory -Path $gwDir -Force | Out-Null
    $cfg = [ordered]@{
        nodePath       = $NodePath
        scriptPath     = (Join-Path $gwDir 'gateway.mjs')
        publicHostname = $HostName
        upstreamHost   = "127.0.0.1:$Port"
        apiUrl         = "http://127.0.0.1:$Port"
        bindAddress    = $BindAddress.Trim()
        httpsPort      = 443
        httpPort       = 80
        tlsCert        = (Join-Path $TlsDir "$HostName.pem")
        tlsKey         = (Join-Path $TlsDir "$HostName-key.pem")
        logFile        = (Join-Path $DataDir 'gateway.log')
    }
    Write-TuttiUtf8Atomic -Path (Join-Path $gwDir 'gateway.json') -Content (($cfg | ConvertTo-Json -Depth 4) + "`n")
}

function Install-TuttiElevatedSetup {
    param(
        [Parameter(Mandatory)][string]$NodePath,
        [string]$HostName = '',
        [string]$BindAddress = '127.0.0.1',
        [string]$CaCertPath = '',
        [string]$HostsPath = (Get-TuttiHostsPath)
    )
    $parts = New-Object System.Collections.Generic.List[string]
    $parts.Add((Get-TuttiFirewallCommand -NodePath $NodePath))
    $needHosts = $HostName -and -not (Test-TuttiHostsHasEntry -HostsPath $HostsPath -HostName $HostName -BindAddress $BindAddress)
    $needCa = $CaCertPath -and (Test-Path -LiteralPath $CaCertPath) -and -not (Test-TuttiCaTrusted $CaCertPath)
    if ($needHosts) { $parts.Add((Get-TuttiHostsCommand -HostName $HostName -HostsPath $HostsPath -BindAddress $BindAddress)) }
    if ($needCa) { $parts.Add((Get-TuttiTrustCaCommand -CaCertPath $CaCertPath)) }

    $command = $parts -join '; '
    if (Invoke-TuttiElevated $command) {
        Write-Output "Windows Firewall lets other computers on this network reach Tutti (rule '$TuttiFirewallRuleName')."
        if ($needHosts) { Write-Output "Updated $BindAddress $HostName in $HostsPath." }
        if ($needCa) { Write-Output "Trusted the Tutti local certificate authority in LocalMachine\Root." }
        return $true
    }
    Write-Warning ("Administrator approval was declined or unavailable, so Windows Firewall" +
        $(if ($needHosts -or $needCa) { " and https://$HostName setup were" } else { " was" }) +
        " not changed yet. Run this in PowerShell as an administrator:`n$command")
    return $false
}

function Uninstall-TuttiElevatedSetup {
    param([string]$HostsPath = (Get-TuttiHostsPath))
    $parts = New-Object System.Collections.Generic.List[string]
    if (Get-NetFirewallRule -DisplayName $TuttiFirewallRuleName -ErrorAction SilentlyContinue) {
        $parts.Add("Remove-NetFirewallRule -DisplayName $(ConvertTo-TuttiPowerShellLiteral $TuttiFirewallRuleName)")
    }
    if (Test-TuttiHostsHasMarker -HostsPath $HostsPath) {
        $parts.Add((Get-TuttiRemoveHostsCommand -HostsPath $HostsPath))
    }
    if ($parts.Count -eq 0) { return }
    $command = $parts -join '; '
    if (-not (Invoke-TuttiElevated $command)) {
        Write-Warning "Some administrator settings remain. Run this in PowerShell as an administrator:`n$command"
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

# The task runs in the interactive user's session. Keep its process outside the node task.
function Install-TuttiSourceWatch([string]$Repo, [string]$AppDir, [string]$WatchHost, [int]$Port) {
    $folder = Join-Path (Get-TuttiDataDir) 'source-watch'
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    @{ App = $AppDir; HostName = $WatchHost; Port = $Port } | ConvertTo-Json |
        Set-Content -LiteralPath (Join-Path $folder 'settings.json') -Encoding UTF8
    Copy-Item -LiteralPath (Join-Path $Repo 'installer\windows\source-watch.ps1') -Destination $folder -Force
    $shell = (Get-Process -Id $PID).Path
    $action = New-ScheduledTaskAction -Execute $shell -WorkingDirectory $Repo -Argument (
        '-NoProfile -NonInteractive -WindowStyle Hidden -File "' + (Join-Path $folder 'source-watch.ps1') + '"')
    $trigger = New-ScheduledTaskTrigger -Once -At (Get-Date).AddMinutes(1) -RepetitionInterval (New-TimeSpan -Minutes 1)
    $settings = New-ScheduledTaskSettingsSet -MultipleInstances IgnoreNew -StartWhenAvailable -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
    $principal = New-ScheduledTaskPrincipal -UserId (Get-TuttiCurrentUser) -LogonType Interactive -RunLevel Limited
    Register-ScheduledTask -TaskName 'Tutti Source Watch' -Action $action -Trigger $trigger -Settings $settings -Principal $principal -Force | Out-Null
}
