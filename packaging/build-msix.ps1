param(
    [string]$Version = "1.0.0.0",
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$DevCache = "E:\LIAFPJ\.dev-cache"
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$env:TEMP = Join-Path $DevCache "temp"
$env:TMP = $env:TEMP
$env:NUGET_PACKAGES = Join-Path $DevCache "nuget\packages"
$env:NUGET_HTTP_CACHE_PATH = Join-Path $DevCache "nuget\http-cache"

New-Item -ItemType Directory -Force -Path $env:TEMP, $env:NUGET_PACKAGES, $env:NUGET_HTTP_CACHE_PATH | Out-Null

$outDir = Join-Path $repoRoot "dist"
$stageDir = Join-Path $outDir "msix-stage"
$publishDir = Join-Path $outDir "publish-$Runtime"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null
if (Test-Path $stageDir) { Remove-Item -Recurse -Force $stageDir }
New-Item -ItemType Directory -Force -Path $stageDir | Out-Null

Write-Host "==> Publishing LIAF.App ($Configuration / $Runtime)..."
dotnet publish "$repoRoot\src\LIAF.App\LIAF.App.csproj" `
    -c $Configuration -p:Platform=x64 -r $Runtime --self-contained true `
    -p:PublishTrimmed=false `
    -o $publishDir

if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }

Write-Host "==> Staging MSIX layout..."
Copy-Item -Recurse -Force "$publishDir\*" $stageDir
$manifestSrc = Join-Path $repoRoot "src\LIAF.App\Package.appxmanifest"
$manifestDst = Join-Path $stageDir "AppxManifest.xml"
(Get-Content $manifestSrc -Raw) -replace 'Version="[^"]+"', "Version=`"$Version`"" | Set-Content -Path $manifestDst -Encoding UTF8

# Locate makeappx.exe from restored Microsoft.Windows.SDK.BuildTools package
$makeAppx = Get-ChildItem -Path (Join-Path $env:NUGET_PACKAGES "microsoft.windows.sdk.buildtools") -Filter "makeappx.exe" -Recurse -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match "\\x64\\" } |
    Select-Object -First 1 -ExpandProperty FullName

if (-not $makeAppx) {
    throw "makeappx.exe not found in $env:NUGET_PACKAGES\microsoft.windows.sdk.buildtools"
}

$msixPath = Join-Path $outDir "LIAF_${Version}_x64.msix"
$appxPath = Join-Path $outDir "LIAF_${Version}_x64.appx"
if (Test-Path $msixPath) { Remove-Item -Force $msixPath }
if (Test-Path $appxPath) { Remove-Item -Force $appxPath }

Write-Host "==> Packing MSIX via $makeAppx..."
& $makeAppx pack /o /v /d $stageDir /p $msixPath
if ($LASTEXITCODE -ne 0) { throw "makeappx pack failed ($LASTEXITCODE)" }

Copy-Item -Force $msixPath $appxPath
Write-Host "==> Created:"
Write-Host "    $msixPath"
Write-Host "    $appxPath"
Write-Host "NOTE: Package is unsigned. Sign with signtool.exe before installing, or distribute unsigned for sideload testing."
