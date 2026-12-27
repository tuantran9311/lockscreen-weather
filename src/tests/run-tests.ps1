# Chay toan bo test (khong goi mang) va in tom tat.
& 'C:\Program Files\dotnet\dotnet.exe' test (Join-Path $PSScriptRoot '..\LockscreenWeather.sln') --nologo 2>&1 |
    Select-String -Pattern 'error CS|Passed!|Failed!|\[FAIL\]|Assert\.|Expected|Actual|Exception' |
    Select-Object -First 40
