# in log lam moi cua app (LocalState cua goi), cau hinh dang dung va tien trinh provider.
# Cach dung: .\app-show-log.ps1 [so-dong-cuoi]
$pkg = Get-AppxPackage -Name 'LockscreenWeather.Desktop'
if (-not $pkg) { 'Goi LockscreenWeather.Desktop chua dang ky.'; return }
$state = Join-Path $env:LOCALAPPDATA "Packages\$($pkg.PackageFamilyName)\LocalState"
$log = Join-Path $state 'refresh-log.txt'
if (Test-Path $log) { Get-Content $log -Tail ([int]($args[0] ?? 60)) } else { "Chua co log: $log" }
'--- so request that trong log ---'
if (Test-Path $log) { (Select-String -Path $log -Pattern ' request ' -SimpleMatch).Count }
'--- cau hinh ---'
$cfg = Join-Path $state 'config.json'
if (Test-Path $cfg) { Get-Content $cfg } else { "Chua co: $cfg (tao tu config.default.json khi provider chay lan dau)" }
'--- tien trinh ---'
Get-Process -Name 'LockscreenWeather.App' -ErrorAction SilentlyContinue | Select-Object Id, SessionId, StartTime
