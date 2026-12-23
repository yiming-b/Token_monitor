param([string]$Wix = 'wix', [switch]$Preview)
$ErrorActionPreference = 'Stop'
Push-Location (Join-Path $PSScriptRoot '..')
try {
    $version = (Get-Content -Raw -LiteralPath VERSION).Trim()
    if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'VERSION must contain major.minor.patch' }
    $sdk = Split-Path (Get-Command dotnet.exe).Source
    dotnet publish src -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableSingleFileAnalyzer=false -p:DebugType=None -o out/win --source https://api.nuget.org/v3/index.json
    if ($LASTEXITCODE) { throw "Publish failed" }
    $binaryVersion = (Get-Item out/win/TokenMonitor.exe).VersionInfo.ProductVersion.Split('+')[0]
    if ($binaryVersion -ne $version) { throw "Expected $version, got $binaryVersion" }
    Copy-Item "$sdk\LICENSE.txt" out/win/DotNetLicense.txt
    Copy-Item "$sdk\ThirdPartyNotices.txt" out/win/
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    & $compiler /nologo /target:winexe /platform:x64 /optimize+ /out:out\win\CloseInstalledMonitor.exe tools\CloseInstalledMonitor.cs
    if ($LASTEXITCODE) { throw "Failed to build the installer helper" }
    $package = if ($Preview) { "out/review/TokenMonitor-preview-windows-x64.msi" } else { "out/TokenMonitor-$version-windows-x64.msi" }
    & $Wix build tools/Installer.wxs -arch x64 -d "Version=$version" -intermediateFolder out/wix -o $package
    if ($LASTEXITCODE) { throw "MSI build failed" }
} finally {
    Pop-Location
}
