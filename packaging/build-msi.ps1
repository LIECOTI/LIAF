param(
    [string]$Version = "1.0.0",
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
$toolsDir = Join-Path $DevCache "tools"

# Fix stale DOTNET_ROOT and allow WiX (net6/net8) to roll forward onto installed .NET 10
$dotnetExe = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if ($dotnetExe) {
    $env:DOTNET_ROOT = Split-Path -Parent $dotnetExe
} elseif (Test-Path "C:\Program Files\dotnet") {
    $env:DOTNET_ROOT = "C:\Program Files\dotnet"
}
$env:DOTNET_ROLL_FORWARD = "Major"

New-Item -ItemType Directory -Force -Path $env:TEMP, $env:NUGET_PACKAGES, $env:NUGET_HTTP_CACHE_PATH, $toolsDir | Out-Null

$outDir = Join-Path $repoRoot "dist"
$publishDir = Join-Path $outDir "publish-$Runtime"
New-Item -ItemType Directory -Force -Path $outDir | Out-Null

if (-not (Test-Path (Join-Path $publishDir "LIAF.App.exe"))) {
    Write-Host "==> Publishing LIAF.App ($Configuration / $Runtime)..."
    dotnet publish "$repoRoot\src\LIAF.App\LIAF.App.csproj" `
        -c $Configuration -p:Platform=x64 -r $Runtime --self-contained true `
        -p:PublishTrimmed=false `
        -o $publishDir
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }
}

$wixExe = Join-Path $toolsDir "wix.exe"
$wixVersion = "4.0.6"
$needInstall = -not (Test-Path $wixExe)
if (-not $needInstall) {
    $verOut = (& $wixExe --version 2>&1) | Out-String
    if ($verOut -notmatch "^4\.") {
        Write-Host "==> Replacing WiX ($($verOut.Trim())) with WiX $wixVersion (no OSMF EULA required)..."
        dotnet tool uninstall --tool-path $toolsDir wix | Out-Null
        $needInstall = $true
    }
}

if ($needInstall) {
    Write-Host "==> Installing WiX Toolset CLI $wixVersion to $toolsDir..."
    dotnet tool install --tool-path $toolsDir wix --version $wixVersion
    if ($LASTEXITCODE -ne 0) { throw "Failed to install WiX $wixVersion" }
}

Write-Host "==> Ensuring WiX UI extension ($wixVersion)..."
& $wixExe extension add -g "WixToolset.UI.wixext/$wixVersion"
if ($LASTEXITCODE -ne 0) { throw "Failed to install WixToolset.UI.wixext/$wixVersion" }

# Generate WiX v4 component group for all published files (replaces v5 <Files>)
Write-Host "==> Generating file harvest manifest..."
$harvestPath = Join-Path $outDir "harvest.wxs"
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine('<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">')
[void]$sb.AppendLine('  <Fragment>')
[void]$sb.AppendLine('    <ComponentGroup Id="PublishedFiles" Directory="INSTALLFOLDER">')

$files = Get-ChildItem -Path $publishDir -File -Recurse
$i = 0
foreach ($f in $files) {
    $i++
    $relDir = $f.DirectoryName.Substring($publishDir.Length).TrimStart('\')
    $escapedPath = [System.Security.SecurityElement]::Escape($f.FullName)
    $subdirAttr = ""
    if ($relDir) {
        $escapedSub = [System.Security.SecurityElement]::Escape($relDir)
        $subdirAttr = " Subdirectory=`"$escapedSub`""
    }
    [void]$sb.AppendLine("      <Component Id=`"cmp_$i`" Guid=`"*`"$subdirAttr>")
    [void]$sb.AppendLine("        <File Id=`"fil_$i`" Source=`"$escapedPath`" KeyPath=`"yes`" />")
    [void]$sb.AppendLine("      </Component>")
}

[void]$sb.AppendLine('    </ComponentGroup>')
[void]$sb.AppendLine('  </Fragment>')
[void]$sb.AppendLine('</Wix>')
[System.IO.File]::WriteAllText($harvestPath, $sb.ToString(), [System.Text.Encoding]::UTF8)

$licenseRtf = Join-Path $PSScriptRoot "License.rtf"
$msiPath = Join-Path $outDir "LIAF_${Version}_x64.msi"
if (Test-Path $msiPath) { Remove-Item -Force $msiPath }

Write-Host "==> Building MSI ($i files)..."
& $wixExe build "$PSScriptRoot\LIAF.wxs" "$harvestPath" `
    -ext "WixToolset.UI.wixext/$wixVersion" `
    -arch x64 `
    -d AppVersion="$Version" `
    -d PublishDir="$publishDir" `
    -d LicenseRtf="$licenseRtf" `
    -o $msiPath

if ($LASTEXITCODE -ne 0) { throw "wix build failed ($LASTEXITCODE)" }
Write-Host "==> Created: $msiPath"
