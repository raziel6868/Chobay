# Bật API (https://localhost:7267) và Web (https://localhost:7274) trong hai cửa sổ riêng.
Set-Location (Join-Path $PSScriptRoot '..')
foreach ($name in 'DB_USER', 'DB_PASS') {
    if (-not [Environment]::GetEnvironmentVariable($name, 'Process')) {
        Set-Item "env:$name" ([Environment]::GetEnvironmentVariable($name, 'User'))
    }
}
Start-Process powershell -ArgumentList '-NoExit', '-Command', 'dotnet run --project src/Chobay.Api --launch-profile https'
Start-Sleep -Seconds 5
Start-Process powershell -ArgumentList '-NoExit', '-Command', 'dotnet run --project src/Chobay.Web --launch-profile https'
