<#
.SYNOPSIS
Installs the Tutti node as a per-user logon task, so it runs in your session, starts when you sign in and restarts after a
crash (L2-031, L2-041). The task needs no administrator rights; adding the Windows Firewall rule that lets other
computers reach the node asks for approval once when PowerShell is not elevated (L2-031 AC4).

.EXAMPLE
./install.ps1                 # publish the node and tray from this checkout (needs dotnet and npm) and install them
./install.ps1 -App <folder>   # install an already published folder holding Tutti.Tray.exe and Tutti.Node.exe
./install.ps1 -Uninstall      # quit Tutti and remove the task and the firewall rule; your data is kept
#>
[CmdletBinding(DefaultParameterSetName = 'Publish')]
param(
    [Parameter(ParameterSetName = 'App', Mandatory)][string]$App,
    [Parameter(ParameterSetName = 'Uninstall', Mandatory)][switch]$Uninstall
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'lib.ps1')

if ($Uninstall) { Uninstall-TuttiTask; Uninstall-TuttiFirewallRule; return }

if (-not $App) {
    $repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
    $App = if ($env:TUTTI_APP_DIR) { $env:TUTTI_APP_DIR } else { Join-Path $env:LOCALAPPDATA 'Programs\Tutti' }
    $rid = if ([System.Runtime.InteropServices.RuntimeInformation]::OSArchitecture -eq 'Arm64') { 'win-arm64' } else { 'win-x64' }
    Uninstall-TuttiTask | Out-Null # the running tray and node hold their files open
    Push-Location (Join-Path $repo 'frontend')
    try { npm ci; if ($LASTEXITCODE) { throw 'npm ci failed' }; npm run build; if ($LASTEXITCODE) { throw 'npm run build failed' } }
    finally { Pop-Location }
    # The node first, then the tray: the tray's self-contained runtime (with Windows Forms) is a superset of the node's.
    foreach ($project in 'Tutti.Node', 'Tutti.Tray') {
        dotnet publish (Join-Path $repo "backend\src\$project") -c Release -r $rid --self-contained -o $App
        if ($LASTEXITCODE) { throw "dotnet publish $project failed" }
    }
}

Install-TuttiTask -AppDir $App
Install-TuttiFirewallRule -NodePath (Join-Path (Resolve-Path $App).Path 'Tutti.Node.exe')
