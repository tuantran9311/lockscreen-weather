# Build LockscreenWeather.App (provider) + LockscreenWeather.Settings, dung layout o %LOCALAPPDATA%\lockscreen-weather-public\layout,
# dang ky goi dev bang Add-AppxPackage -Register (can Developer Mode da bat).
# KHONG go goi cu (Remove-AppxPackage) de giu LocalState (cau hinh, cache, log) va widget da ghim.
# -ChiTaoLayout: chi build + dung layout (KHONG dang ky dev), de dong goi .msix.
param([switch]$ChiTaoLayout)
$ErrorActionPreference = 'Stop'

$dotnet  = 'C:\Program Files\dotnet\dotnet.exe'
$pkgName = 'LockscreenWeather.Desktop'
$appProc = 'LockscreenWeather.App'
$root    = Join-Path $env:LOCALAPPDATA 'lockscreen-weather-public'
$build   = Join-Path $root 'build'
$layout  = Join-Path $root 'layout'

New-Item -ItemType Directory -Force $root | Out-Null

# Build ngoai o mang: copy nguon (App + Core, giu duong dan tuong doi cua ProjectReference) sang o cuc bo.
if (Test-Path $build) { Remove-Item -Recurse -Force $build }
foreach ($proj in 'LockscreenWeather.App', 'LockscreenWeather.Settings', 'LockscreenWeather.Core') {
    $dst = Join-Path $build $proj
    New-Item -ItemType Directory -Force $dst | Out-Null
    Get-ChildItem (Join-Path $PSScriptRoot $proj) -Exclude 'bin', 'obj' | Copy-Item -Destination $dst -Recurse
}

foreach ($proj in 'LockscreenWeather.App', 'LockscreenWeather.Settings') {
    & $dotnet publish (Join-Path $build "$proj\$proj.csproj") -c Release -o (Join-Path $build 'publish') --nologo "-p:PathMap=$build=/_/" -p:DebugType=none -p:Deterministic=true
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish $proj loi ($LASTEXITCODE)" }
}

# Dung tien trinh provider + app quan ly cua CHINH goi nay (neu dang chay) truoc khi thay file trong layout.
function Stop-Provider {
    $procs = Get-Process -Name $appProc, 'LockscreenWeather.Settings' -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -and $_.Path.StartsWith($layout, [StringComparison]::OrdinalIgnoreCase) }
    $procs | Stop-Process -Force
    $procs | Wait-Process -Timeout 10 -ErrorAction SilentlyContinue
}

# Host Widgets co the kich hoat lai provider ngay sau khi dung, va file exe chua nha khoa ngay:
# dung + xoa, thu lai toi da 5 lan.
for ($i = 1; (Test-Path $layout) -and $i -le 5; $i++) {
    Stop-Provider
    try { Remove-Item -Recurse -Force $layout -ErrorAction Stop }
    catch { Write-Host "Xoa layout lan $i that bai: $($_.Exception.Message)"; Start-Sleep -Seconds 2 }
}
if (Test-Path $layout) { throw "Khong xoa duoc layout cu: $layout" }
New-Item -ItemType Directory -Force $layout, (Join-Path $layout 'Assets'), (Join-Path $layout 'Public') | Out-Null
Copy-Item (Join-Path $build 'publish\*') $layout -Recurse
Copy-Item (Join-Path $PSScriptRoot 'LockscreenWeather.App\AppxManifest.xml') $layout
# Giay phep MIT (app + bo icon) phai di kem ban phan phoi.
Copy-Item (Join-Path $PSScriptRoot '..\LICENSE'), (Join-Path $PSScriptRoot '..\THIRD-PARTY-NOTICES.md') $layout
# Goi dong thu cong khong tu sinh resources.pri: dung PRI cua app WinUI (Settings) lam resources.pri cua goi.
# (publish khong chep .pri -> lay tu thu muc bin cua ban Release.)
$pri = Get-ChildItem (Join-Path $build 'LockscreenWeather.Settings\bin\Release') -Recurse -Filter 'LockscreenWeather.Settings.pri' | Select-Object -First 1
if (-not $pri) { throw 'Khong thay LockscreenWeather.Settings.pri' }
Copy-Item $pri.FullName (Join-Path $layout 'resources.pri')

# Anh tai nguyen toi thieu (ve bang System.Drawing): mat troi tren nen xanh.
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

if ($ChiTaoLayout) { Write-Host "Layout xong (khong dang ky): $layout"; return }

Add-AppxPackage -Register (Join-Path $layout 'AppxManifest.xml') -ForceApplicationShutdown -ForceUpdateFromAnyVersion
Get-AppxPackage -Name $pkgName | Format-List Name, Version, PackageFullName, PackageFamilyName, InstallLocation, Status
