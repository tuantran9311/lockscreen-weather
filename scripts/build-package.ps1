<#
.SYNOPSIS
  Builds both programs and assembles the MSIX layout in %LOCALAPPDATA%\lockscreen-weather-public\layout.
.DESCRIPTION
  Without -LayoutOnly it also registers the layout for the current user, which needs Developer Mode.
  An installed development version is updated, not removed, so its settings and pinned widgets stay.
#>
param([switch]$LayoutOnly)   # used by installer\build-installer.ps1
$ErrorActionPreference = 'Stop'

$pkgName = 'LockscreenWeather.Desktop'
$repo    = Split-Path $PSScriptRoot
$src     = Join-Path $repo 'src'
$root    = Join-Path $env:LOCALAPPDATA 'lockscreen-weather-public'
$build   = Join-Path $root 'build'
$layout  = Join-Path $root 'layout'
$apps    = 'LockscreenWeather.App', 'LockscreenWeather.Settings'

# Build a copy on the local disk: the repository may be on a network drive.
New-Item -ItemType Directory -Force $root | Out-Null
if (Test-Path $build) { Remove-Item -Recurse -Force $build }
foreach ($proj in $apps + 'LockscreenWeather.Core') {
    $dst = Join-Path $build $proj
    New-Item -ItemType Directory -Force $dst | Out-Null
    Get-ChildItem (Join-Path $src $proj) -Exclude 'bin', 'obj' | Copy-Item -Destination $dst -Recurse
}
foreach ($proj in $apps) {
    & dotnet publish (Join-Path $build "$proj\$proj.csproj") -c Release -o (Join-Path $build 'publish') --nologo "-p:PathMap=$build=/_/" -p:DebugType=none -p:Deterministic=true
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish $proj failed ($LASTEXITCODE)" }
}

# Stops only programs that run from this layout.
function Stop-LayoutProcess {
    $procs = Get-Process -Name $apps -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($layout, [StringComparison]::OrdinalIgnoreCase) }
    $procs | Stop-Process -Force
    $procs | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue
}

# Windows may start the provider again at once, and files stay locked for a moment: try up to 5 times.
for ($i = 1; (Test-Path $layout) -and $i -le 5; $i++) {
    Stop-LayoutProcess
    try { Remove-Item -Recurse -Force $layout -ErrorAction Stop }
    catch { Write-Host "Removing the old layout, attempt ${i}: $($_.Exception.Message)"; Start-Sleep -Seconds 2 }
}
if (Test-Path $layout) { throw "Cannot remove the old layout: $layout" }
New-Item -ItemType Directory -Force $layout, (Join-Path $layout 'Assets'), (Join-Path $layout 'Public'), (Join-Path $layout 'licenses') | Out-Null
Copy-Item (Join-Path $build 'publish\*') $layout -Recurse
Copy-Item (Join-Path $src 'LockscreenWeather.App\AppxManifest.xml') $layout

# License texts must travel with the binaries. Those of the NuGet packages are copied from the versions actually used.
Copy-Item (Join-Path $repo 'LICENSE'), (Join-Path $repo 'THIRD-PARTY-NOTICES.md') $layout
foreach ($proj in $apps) {
    $assets = Get-Content -Raw (Join-Path $build "$proj\obj\project.assets.json") | ConvertFrom-Json -AsHashtable
    $cache = @($assets.packageFolders.Keys)[0]
    foreach ($lib in $assets.libraries.GetEnumerator() | Where-Object { $_.Value.type -eq 'package' -and $_.Key -notmatch 'BuildTools' }) {
        $dir = Join-Path $cache $lib.Value.path
        $texts = @(Get-ChildItem $dir -File | Where-Object { $_.Name -match '^(license|notice|third-?party-?notices)(\.(txt|md))?$' })
        if (-not $texts) { throw "No license text in $dir" }
        $target = New-Item -ItemType Directory -Force (Join-Path $layout "licenses\$($lib.Key.Replace('/', ' '))")
        $texts | Copy-Item -Destination $target -Force
    }
}

# A package assembled by hand has no resources.pri: use the one of the WinUI app. Publish does not copy it.
$pri = Get-ChildItem (Join-Path $build 'LockscreenWeather.Settings\bin\Release') -Recurse -Filter 'LockscreenWeather.Settings.pri' | Select-Object -First 1
if (-not $pri) { throw 'LockscreenWeather.Settings.pri not found' }
Copy-Item $pri.FullName (Join-Path $layout 'resources.pri')

# Package images, drawn here: a yellow sun on blue.
Add-Type -AssemblyName System.Drawing
function New-Png([string]$path, [int]$w, [int]$h) {
    $bmp = New-Object System.Drawing.Bitmap $w, $h
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.Clear([System.Drawing.Color]::FromArgb(255, 0, 90, 158))
    $d = [Math]::Min($w, $h) * 0.5
    $brush = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 255, 185, 0))
    $g.FillEllipse($brush, ($w - $d) / 2, ($h - $d) / 2, $d, $d)
    $g.Dispose(); $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
}
$assets = Join-Path $layout 'Assets'
New-Png (Join-Path $assets 'StoreLogo.png') 50 50
New-Png (Join-Path $assets 'Square44x44Logo.png') 44 44
New-Png (Join-Path $assets 'Square150x150Logo.png') 150 150
New-Png (Join-Path $assets 'Screenshot.png') 300 304

if ($LayoutOnly) { Write-Host "Layout: $layout"; return }

Add-AppxPackage -Register (Join-Path $layout 'AppxManifest.xml') -ForceApplicationShutdown -ForceUpdateFromAnyVersion
Get-AppxPackage -Name $pkgName | Format-List Name, Version, PackageFullName, PackageFamilyName, InstallLocation, Status
