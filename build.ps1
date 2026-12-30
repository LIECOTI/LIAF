param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Debug",
    [ValidateSet("x64", "x86", "ARM64")]
    [string]$Platform = "x64"
)

$ErrorActionPreference = "Stop"

# Keep MSBuild temp files and NuGet caches on E: to avoid filling up C:
$cacheRoot = "E:\LIAFPJ\.dev-cache"
$env:TEMP = Join-Path $cacheRoot "temp"
$env:TMP = $env:TEMP
$env:NUGET_PACKAGES = Join-Path $cacheRoot "nuget\packages"
$env:NUGET_HTTP_CACHE_PATH = Join-Path $cacheRoot "nuget\http-cache"

New-Item -ItemType Directory -Force -Path $env:TEMP, $env:NUGET_PACKAGES, $env:NUGET_HTTP_CACHE_PATH | Out-Null

Write-Host "Using TEMP=$env:TEMP"
Write-Host "Using NUGET_PACKAGES=$env:NUGET_PACKAGES"

dotnet build "$PSScriptRoot\LIAF.slnx" -c $Configuration -p:Platform=$Platform
