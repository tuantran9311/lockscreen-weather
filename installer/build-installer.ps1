<#
.SYNOPSIS
  Builds, packs and signs the MSIX, then compiles the installer .exe. Installs nothing.
.DESCRIPTION
  Needs: .NET 10 SDK, Windows SDK (makeappx, signtool), Inno Setup 6.7+ and the signing certificate, with its private key,
  in Cert:\CurrentUser\My. The certificate subject must equal Publisher in AppxManifest.xml.
  Output: %LOCALAPPDATA%\lockscreen-weather-public\packages (outside the source tree).
#>
param(
    [string]$Iscc = (Join-Path $env:LOCALAPPDATA 'lockscreen-weather-public\tools\inno\ISCC.exe'),
    [string]$Suffix = '',          # test builds only
    [string[]]$ExtraDefines = @(), # test builds only, for example NetMajor=99
    [string]$Compression = 'lzma2/max',
    [switch]$ReusePackage          # compile the .exe again around the .msix that is already there
)
$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot '..\src'
$out = Join-Path $env:LOCALAPPDATA 'lockscreen-weather-public'
$packages = New-Item -ItemType Directory -Force (Join-Path $out 'packages')

$identity = ([xml](Get-Content -Raw (Join-Path $src 'LockscreenWeather.App\AppxManifest.xml'))).Package.Identity
$version = $identity.Version
$msix = Join-Path $packages "$($identity.Name)_${version}_x64.msix"
$certs = @(Get-ChildItem Cert:\CurrentUser\My -CodeSigningCert | Where-Object { $_.Subject -eq $identity.Publisher -and $_.HasPrivateKey })
if ($certs.Count -ne 1) { throw "Expected one signing certificate '$($identity.Publisher)' in CurrentUser\My, found $($certs.Count)" }
$thumb = $certs[0].Thumbprint
if (-not (Test-Path $Iscc)) { throw "Inno Setup compiler not found: $Iscc" }

if (-not $ReusePackage) {
    $kit = Get-ChildItem 'C:\Program Files (x86)\Windows Kits\10\bin' -Directory -Filter '10.*' | Sort-Object { [version]$_.Name } -Descending |
        ForEach-Object { Join-Path $_.FullName 'x64' } | Where-Object { Test-Path (Join-Path $_ 'signtool.exe') } | Select-Object -First 1
    if (-not $kit) { throw 'Windows SDK (signtool x64) not found' }
    & (Join-Path $PSScriptRoot '..\scripts\build-package.ps1') -LayoutOnly | Out-Null
    & (Join-Path $kit 'makeappx.exe') pack /o /d (Join-Path $out 'layout') /p $msix | Out-Null
    if ($LASTEXITCODE) { throw "makeappx failed ($LASTEXITCODE)" }
    & (Join-Path $kit 'signtool.exe') sign /fd SHA256 /s My /sha1 $thumb $msix | Out-Null
    if ($LASTEXITCODE) { throw "signtool failed ($LASTEXITCODE)" }
}
if ((Get-AuthenticodeSignature $msix).SignerCertificate.Thumbprint -ne $thumb) { throw "$msix is not signed with $thumb" }
$cer = Join-Path $packages 'LockscreenWeather-public.cer'
Export-Certificate -Cert $certs[0] -FilePath $cer | Out-Null

# Package family name = name + hash of the publisher: ask Windows through the package itself.
Add-Type -Namespace Native -Name Package -MemberDefinition @'
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
public struct PackageId { public uint Reserved; public uint Architecture; public ulong Version; public string Name; public string Publisher; public string ResourceId; public string PublisherId; }
[System.Runtime.InteropServices.DllImport("kernel32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
public static extern int PackageFamilyNameFromId(ref PackageId id, ref uint length, System.Text.StringBuilder name);
'@
$id = New-Object Native.Package+PackageId
$id.Name = $identity.Name; $id.Publisher = $identity.Publisher
$length = [uint32]256; $family = New-Object Text.StringBuilder 256
if ([Native.Package]::PackageFamilyNameFromId([ref]$id, [ref]$length, $family)) { throw 'PackageFamilyNameFromId failed' }

$name = "LockscreenWeather-Setup-$version-x64$Suffix"
$defines = @("AppVersion=$version", "Thumbprint=$thumb", "FamilyName=$family", "MsixPath=$msix", "CerPath=$cer", "OutputDir=$packages", "OutputName=$name", "Compression=$Compression") + $ExtraDefines
& $Iscc /Qp ($defines | ForEach-Object { "/D$_" }) (Join-Path $PSScriptRoot 'LockscreenWeather.iss')
if ($LASTEXITCODE) { throw "Inno Setup failed ($LASTEXITCODE)" }
$exe = Join-Path $packages "$name.exe"
"$((Get-FileHash $exe).Hash.ToLower())  $name.exe" | Set-Content "$exe.sha256"
Write-Host "$exe`n$(Get-Content "$exe.sha256")`nfamily $family, certificate $thumb"
