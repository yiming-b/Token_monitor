# Run from the repository with PowerShell and a .NET 10 SDK.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$build = Join-Path $root 'out'
$target = Join-Path $env:LOCALAPPDATA 'TokenMonitor'
$exe = Join-Path $target 'TokenMonitor.exe'

$sdk = Join-Path $env:LOCALAPPDATA 'TokenMonitor-Build\dotnet\dotnet.exe'
if (-not (Test-Path -LiteralPath $sdk)) { $sdk = 'dotnet' }
& $sdk publish (Join-Path $root 'src') -c Release -r win-x64 --self-contained false `
    -p:PublishSelfContained=false -p:PublishSingleFile=true -p:EnableSingleFileAnalyzer=false `
    -p:DebugType=None -o $build --source https://api.nuget.org/v3/index.json
if ($LASTEXITCODE -ne 0) { throw "Publish failed." }

New-Item -ItemType Directory -Force -Path $target | Out-Null
Copy-Item -LiteralPath (Join-Path $build 'TokenMonitor.exe') -Destination $exe -Force
$desktop = [Environment]::GetFolderPath('DesktopDirectory')
$shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $desktop 'Token Monitor.lnk'))
$shortcut.TargetPath = $exe
$shortcut.WorkingDirectory = $target
$shortcut.IconLocation = "$exe,0"
$shortcut.Description = 'Check five-hour and weekly usage limits'
$shortcut.Save()
Write-Output "Installed $exe and a desktop shortcut."
