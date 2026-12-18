param([string]$Wix = 'wix')
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $version = ([xml](Get-Content src/TokenMonitor.csproj -Raw)).Project.PropertyGroup.Version
    $sdk = Split-Path (Get-Command dotnet.exe).Source
    dotnet publish src -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableSingleFileAnalyzer=false -p:DebugType=None -o out/win --source https://api.nuget.org/v3/index.json
    if ($LASTEXITCODE) { throw "Publish failed" }
    Copy-Item "$sdk\LICENSE.txt" out/win/DotNetLicense.txt
    Copy-Item "$sdk\ThirdPartyNotices.txt" out/win/
    & $Wix build tools/Installer.wxs -arch x64 -d "Version=$version" -intermediateFolder out/wix -o "out/TokenMonitor-$version-windows-x64.msi"
    if ($LASTEXITCODE) { throw "MSI build failed" }
} finally {
    Pop-Location
}
