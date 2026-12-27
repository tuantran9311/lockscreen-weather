<#
  Helper of the Lockscreen Weather installer. Windows PowerShell 5.1, ASCII only, never asks for admin rights:
  the only elevated step (certutil on LocalMachine\TrustedPeople) is started by the installer itself.
  Exit code: check = 256 + flags; install / uninstall = 0 or one of the codes below. Details go to -Detail.
#>
param(
    [Parameter(Mandatory)][ValidateSet('check', 'install', 'uninstall')][string]$Action,
    [string]$Detail, [string]$Msix, [string]$Version = '0.0.0.0', [string]$Thumbprint,
    [string]$NetMajor = '10', [string]$RuntimeName = 'Microsoft.WindowsAppRuntime.2', [string]$RuntimeMin = '2.7.2.0'
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$PackageName = 'LockscreenWeather.Desktop'   # this app only; other packages are never touched

function Note([string]$text) { if ($Detail) { Add-Content -LiteralPath $Detail -Value $text -Encoding UTF8 } }
function Get-Current { Get-AppxPackage -Name $PackageName | Select-Object -First 1 }

function Test-Net {
    $roots = @(Join-Path $env:ProgramW6432 'dotnet')
    $reg = Get-ItemProperty 'HKLM:\SOFTWARE\WOW6432Node\dotnet\Setup\InstalledVersions\x64' -ErrorAction SilentlyContinue
    if ($reg -and $reg.PSObject.Properties['InstallLocation']) { $roots += $reg.InstallLocation }
    foreach ($root in $roots | Select-Object -Unique) {
        $dir = Join-Path $root 'shared\Microsoft.NETCore.App'
        # previews ("10.0.0-rc.1") do not count
        $found = @(Get-ChildItem $dir -Directory -ErrorAction SilentlyContinue | Where-Object { $_.Name -match "^$NetMajor\.\d+\.\d+$" })
        if ($found) { Note ".NET: $($found.Name -join ', ')"; return $true }
    }
    Note ".NET ${NetMajor}: not found"
    return $false
}

function Test-Runtime {
    $found = @(Get-AppxPackage -Name $RuntimeName | Where-Object { "$($_.Architecture)" -eq 'X64' -and [version]$_.Version -ge [version]$RuntimeMin })
    Note "$RuntimeName >= ${RuntimeMin}: $(if ($found) { $found.Version -join ', ' } else { 'not found' })"
    return $found.Count -gt 0
}

# Windows 11 allows signed packages from outside the Store unless a policy turns it off.
function Test-SideloadBlocked {
    foreach ($key in 'HKLM:\SOFTWARE\Policies\Microsoft\Windows\Appx', 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AppModelUnlock') {
        $p = Get-ItemProperty $key -ErrorAction SilentlyContinue
        if ($p -and $p.PSObject.Properties['AllowAllTrustedApps']) { return $p.AllowAllTrustedApps -eq 0 }
    }
    return $false
}

# Not the Cert: drive: it is missing when the installer was started from PowerShell 7 (inherited PSModulePath).
function Test-Certificate {
    $store = New-Object Security.Cryptography.X509Certificates.X509Store 'TrustedPeople', 'LocalMachine'
    $store.Open('ReadOnly')
    try { return @($store.Certificates | Where-Object { $_.Thumbprint -eq $Thumbprint }).Count -gt 0 } finally { $store.Close() }
}

function Invoke-Check {
    $flags = 0
    if (-not (Test-Net)) { $flags += 1 }
    if (-not (Test-Runtime)) { $flags += 2 }
    if (Test-SideloadBlocked) { $flags += 4 }
    $current = Get-Current
    Note "installed: $(if ($current) { "$($current.Version) $($current.Status)" } else { 'none' })"
    if ($current -and [version]$current.Version -gt [version]$Version) { $flags += 8 }
    if (Test-Certificate) { $flags += 16 }
    return 256 + $flags
}

function Invoke-Install {
    $current = Get-Current
    if ($current -and [version]$current.Version -eq [version]$Version -and "$($current.Status)" -eq 'Ok') { Note 'already installed'; return 0 }
    for ($try = 1; ; $try++) {
        try {
            # Target only: closes the processes of this package (widget provider, settings window) and nothing else.
            Add-AppxPackage -Path $Msix -ForceTargetApplicationShutdown
            break
        }
        catch {
            $text = $_.Exception.Message
            Note "try ${try}: $text"
            if ($text -match '0x80073D02' -and $try -lt 4) { Start-Sleep -Seconds 2; continue }   # the widget host started it again
            if ($text -match '0x80073D02') { return 10 }
            if ($text -match '0x800B0109|0x800B010A') { return 11 }
            if ($text -match '0x80073CF3') { return 12 }
            if ($text -match '0x80073D06') { return 13 }
            return 14
        }
    }
    $now = Get-Current
    if (-not $now -or [version]$now.Version -ne [version]$Version -or "$($now.Status)" -ne 'Ok') { Note 'not found after installing'; return 15 }
    Note "installed $($now.PackageFullName)"
    return 0
}

function Invoke-Uninstall {
    $current = Get-Current
    if ($current) { Remove-AppxPackage -Package $current.PackageFullName }
    if (Get-Current) { Note 'still present after removing'; return 16 }
    Note $(if ($current) { "removed $($current.PackageFullName)" } else { 'was not installed' })
    return 0
}

try {
    $code = switch ($Action) { 'check' { Invoke-Check } 'install' { Invoke-Install } 'uninstall' { Invoke-Uninstall } }
}
catch {
    Note $_.Exception.Message
    $code = 14
}
exit $code
