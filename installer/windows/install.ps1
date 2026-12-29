<#
.SYNOPSIS
Installs the Tutti node as a per-user logon task, so it runs in your session, starts when you sign in and restarts after a
crash (L2-031, L2-041). Unless -NoHttps is given, it also serves the local node at https://tutti.local over a trusted local
certificate (L2-058). Adding the Windows Firewall rule (L2-031 AC4), the hosts entry and the local CA trust asks for
administrator approval once when PowerShell is not elevated.

.EXAMPLE
./install.ps1                 # publish the node, cli and tray from this checkout (needs dotnet and npm) and install them
./install.ps1 -App <folder>   # install an already published folder holding Tutti.Tray.exe and Tutti.Node.exe
./install.ps1 -NoHttps        # install without setting up https://tutti.local
./install.ps1 -Force          # restart at once; otherwise an upgrade lets running jobs finish first (L2-279), for up to 4 hours
                              # (TUTTI_UPDATE_WAIT, in seconds), then exits with 75 and keeps the old version
./install.ps1 -Uninstall      # quit Tutti and remove the task, gateway, firewall rule, hosts entry and tutti from PATH; your data is kept
#>
[CmdletBinding(DefaultParameterSetName = 'Publish')]
param(
    [Parameter(ParameterSetName = 'App', Mandatory)][string]$App,
    [Parameter(ParameterSetName = 'Uninstall', Mandatory)][switch]$Uninstall,
    [Parameter(ParameterSetName = 'Publish')][Parameter(ParameterSetName = 'App')][string]$HostName = 'tutti.local',
    [Parameter(ParameterSetName = 'Publish')][Parameter(ParameterSetName = 'App')][int]$Port = 0,
    [Parameter(ParameterSetName = 'Publish')][Parameter(ParameterSetName = 'App')][switch]$NoHttps,
    [Parameter(ParameterSetName = 'Publish')][Parameter(ParameterSetName = 'App')][switch]$Force
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')

$DefaultApp = if ($env:TUTTI_APP_DIR) { $env:TUTTI_APP_DIR }
    elseif ($env:LOCALAPPDATA) { Join-Path $env:LOCALAPPDATA 'Programs\Tutti' }
    else { Join-Path $HOME '.local/lib/tutti' }

if ($Uninstall) {
    $watch = Join-Path (Get-TuttiDataDir) 'source-watch'
    if ((Test-Path (Join-Path $watch 'settings.json')) -and (Get-ScheduledTask -TaskName 'Tutti Source Watch' -ErrorAction SilentlyContinue)) {
        Stop-ScheduledTask -TaskName 'Tutti Source Watch'
        Unregister-ScheduledTask -TaskName 'Tutti Source Watch' -Confirm:$false
    }
    foreach ($name in 'settings.json', 'source-watch.ps1', 'tutti.dll', 'tutti.runtimeconfig.json') {
        Remove-Item -LiteralPath (Join-Path $watch $name) -Force -ErrorAction SilentlyContinue
    }
    $installedTool = Join-Path (Get-TuttiDataDir) 'global-tool'
    if (Test-Path -LiteralPath $installedTool) {
        if (Test-Path -LiteralPath (Join-Path (Get-Content -LiteralPath $installedTool -Raw).Trim() 'tutti.exe')) {
            dotnet tool uninstall --global QuinntyneBrown.Tutti.Cli
            if ($LASTEXITCODE) { throw 'Cannot uninstall the tutti global tool' }
        }
        Remove-Item -LiteralPath $installedTool
    }
    Uninstall-TuttiTask
    $gwDir = Join-Path $DefaultApp 'gateway'
    if (Test-Path -LiteralPath $gwDir) { Remove-Item -LiteralPath $gwDir -Recurse -Force }
    Uninstall-TuttiElevatedSetup
    Remove-TuttiCommandPath -AppDir $DefaultApp
    return
}

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$resolvedPort = Get-TuttiPort -Port $Port
if (-not $App) {
    $sourceBuild = $true
    $App = $DefaultApp
    $rid = if ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq 'Arm64') { 'win-arm64' } else { 'win-x64' }
    $staged = "$App.new"
    $wait = if ($env:TUTTI_UPDATE_WAIT) { [int]$env:TUTTI_UPDATE_WAIT } else { 14400 }
    $until = $null
    # Commits made while the jobs finish are built too, so they cost one restart and not one each.
    do {
        $version = Get-TuttiRepoVersion $repo
        if (Test-Path -LiteralPath $staged) { Remove-Item -LiteralPath $staged -Recurse -Force }
        Push-Location (Join-Path $repo 'frontend')
        try { npm ci; if ($LASTEXITCODE) { throw 'npm ci failed' }; npm run build; if ($LASTEXITCODE) { throw 'npm run build failed' } }
        finally { Pop-Location }
        # The node first, then the tray: the tray's self-contained runtime (with Windows Forms) is a superset of the node's.
        # The tutti command (L2-079) shares the same runtime files.
        foreach ($project in 'Tutti.Node', 'Tutti.Cli', 'Tutti.Tray') {
            dotnet publish (Join-Path $repo "backend\src\$project") -c Release -r $rid --self-contained -o $staged
            if ($LASTEXITCODE) { throw "dotnet publish $project failed" }
        }
        if (-not $until) { $until = (Get-Date).AddSeconds($wait) }
        if (-not (Wait-TuttiJobs -Version $version -Force:$Force -Until $until)) {
            Stop-TuttiWait
            Remove-Item -LiteralPath $staged -Recurse -Force
            exit 75
        }
    } while ((Get-TuttiRepoVersion $repo) -ne $version)
    $feed = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString())
    try {
        dotnet pack (Join-Path $repo 'backend\src\Tutti.Cli') -c Release -o $feed
        if ($LASTEXITCODE) { throw 'Cannot package the tutti global tool' }
        dotnet tool update --global QuinntyneBrown.Tutti.Cli --version $version --source $feed
        if ($LASTEXITCODE) { throw 'Cannot install the tutti global tool' }
    } finally {
        if (Test-Path -LiteralPath $feed) { Remove-Item -LiteralPath $feed -Recurse -Force }
    }
    Uninstall-TuttiTask | Out-Null # the running tray, gateway and node hold their files open
    New-Item -ItemType Directory -Force -Path $App | Out-Null
    Copy-Item -Path (Join-Path $staged '*') -Destination $App -Recurse -Force
    Remove-Item -LiteralPath $staged -Recurse -Force
} elseif (-not (Wait-TuttiJobs -Version (Get-TuttiRepoVersion $repo) -Force:$Force)) {
    Stop-TuttiWait
    exit 75
}

$resolvedApp = (Resolve-Path $App).Path
$dataDir = Get-TuttiDataDir
$tlsDir = Join-Path $dataDir 'tls'
$caCertPath = ''
$bindAddress = '127.0.0.1'
$httpsConfigured = $false

if ($NoHttps) {
    $gwDir = Join-Path $resolvedApp 'gateway'
    if (Test-Path -LiteralPath $gwDir) { Remove-Item -LiteralPath $gwDir -Recurse -Force }
} else {
    $nodeBin = Get-TuttiNodePath
    if (-not $nodeBin) {
        Write-Warning "Node.js was not found on PATH, so https://$HostName was not configured. Install Node.js 20+ and re-run install.ps1, or pass -NoHttps."
    } elseif (-not (Install-TuttiGatewayFiles -RepoRoot $repo -AppDir $resolvedApp)) {
        Write-Warning "Gateway scripts were not found, so https://$HostName was not configured."
    } else {
        Ensure-TuttiLocalCert -TlsDir $tlsDir -HostName $HostName
        $bindAddress = Resolve-TuttiGatewayBindAddress -AppDir $resolvedApp
        Write-TuttiGatewayConfig -AppDir $resolvedApp -TlsDir $tlsDir -DataDir $dataDir -HostName $HostName -Port $resolvedPort -NodePath $nodeBin -BindAddress $bindAddress
        $caCertPath = Join-Path $tlsDir 'ca.pem'
        $httpsConfigured = $true
    }
}

Stop-TuttiWait # the new node must not wait for its own update
Install-TuttiTask -AppDir $resolvedApp -Port $resolvedPort
# Background upgrades reuse the firewall and trust settings established at installation.
$elevatedOk = $true
if (-not $env:TUTTI_WATCH_DEPLOY) {
    $elevatedOk = Install-TuttiElevatedSetup `
        -NodePath (Join-Path $resolvedApp 'Tutti.Node.exe') `
        -HostName $(if ($httpsConfigured) { $HostName } else { '' }) `
        -BindAddress $bindAddress `
        -CaCertPath $caCertPath
}
if ($sourceBuild) {
    $cliHome = if ($env:DOTNET_CLI_HOME) { $env:DOTNET_CLI_HOME } else { $HOME }
    $tools = Join-Path $cliHome '.dotnet\tools'
    Set-Content -LiteralPath (Join-Path $dataDir 'global-tool') -Value $tools -Encoding UTF8
    Remove-TuttiCommandPath -AppDir $resolvedApp
    Add-TuttiCommandPath -AppDir $tools
} else {
    Add-TuttiCommandPath -AppDir $resolvedApp
}

if ($httpsConfigured -and $elevatedOk) {
    try { [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12 } catch { }
    $httpsAddress = "https://$HostName"
    $timeout = if ($env:TUTTI_HEALTH_TIMEOUT) { [int]$env:TUTTI_HEALTH_TIMEOUT } else { 15 }
    $deadline = (Get-Date).AddSeconds($timeout)
    $answered = $false
    do {
        try {
            if ((Invoke-WebRequest -Uri "$httpsAddress/api/health" -TimeoutSec 2 -UseBasicParsing).StatusCode -eq 200) {
                $answered = $true
                break
            }
        } catch { Start-Sleep -Milliseconds 500 }
    } while ((Get-Date) -lt $deadline)
    if ($answered) {
        Write-Output "Open $httpsAddress/"
    } else {
        Write-Warning "The local gateway did not answer at $httpsAddress/api/health within $timeout s. See $(Join-Path $dataDir 'gateway.log')"
    }
}

if ($sourceBuild -and $repo -eq 'C:\projects\tutti' -and (Test-Path "$repo\.git" -PathType Container) -and -not $env:TUTTI_WATCH_DEPLOY) {
    $tip = git -C $repo rev-parse HEAD
    if ($LASTEXITCODE) { throw 'Cannot read the installed commit' }
    Set-Content -LiteralPath "$repo\.git\tutti-deployed" -Value $tip -Encoding ASCII
    Install-TuttiSourceWatch -Repo $repo -AppDir $resolvedApp -WatchHost $(if ($NoHttps) { '-' } else { $HostName }) -Port $resolvedPort
}
