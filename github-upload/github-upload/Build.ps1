param([switch]$Package)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$metadata = Join-Path $env:WINDIR 'System32\WinMetadata'
$systemRuntime = Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\System.Runtime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.dll'
$interop = Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\System.Runtime.InteropServices.WindowsRuntime\v4.0_4.0.0.0__b03f5f7f11d50a3a\System.Runtime.InteropServices.WindowsRuntime.dll'
$output = Join-Path $PSScriptRoot 'build'
$exe = Join-Path $output 'BatteryTracker.exe'
$sources = Get-ChildItem (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File

New-Item -ItemType Directory -Path $output -Force | Out-Null
& "$framework\csc.exe" /nologo /target:winexe /platform:x64 /optimize+ "/out:$exe" "/r:$systemRuntime" "/r:$interop" "/r:$metadata\Windows.Devices.winmd" "/r:$metadata\Windows.Foundation.winmd" $sources.FullName
if ($LASTEXITCODE -ne 0) { throw "C# compiler exited with code $LASTEXITCODE" }

if ($Package) {
    $dist = Join-Path $PSScriptRoot 'dist'
    New-Item -ItemType Directory -Path $dist -Force | Out-Null
    Compress-Archive -LiteralPath $exe, (Join-Path $PSScriptRoot 'README.md') -DestinationPath (Join-Path $dist 'BatteryTracker-win-x64.zip') -Force
}

