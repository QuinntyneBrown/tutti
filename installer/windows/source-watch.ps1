# L2-320. Loading the published runtime in-place would lock it during the upgrade.
# The source build already requires the .NET SDK and tutti.dll has no package dependencies.
$ErrorActionPreference = 'Stop'
$config = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'settings.json') -Raw | ConvertFrom-Json
$env:TUTTI_WATCH_HOST = $config.HostName
$env:TUTTI_WATCH_PORT = $config.Port
$env:TUTTI_WATCH_SHELL = (Get-Process -Id $PID).Path
$cli = Join-Path $PSScriptRoot 'tutti.dll'
Copy-Item -LiteralPath (Join-Path $config.App 'tutti.dll') -Destination $cli -Force
'{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}' |
    Set-Content -LiteralPath (Join-Path $PSScriptRoot 'tutti.runtimeconfig.json') -Encoding ASCII
& dotnet $cli update-check
exit $LASTEXITCODE
