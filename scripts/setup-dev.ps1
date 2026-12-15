# Chạy một lần sau khi clone repo: kiểm tra biến môi trường DB và tạo JWT key trong user-secrets.
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')

foreach ($name in 'DB_USER', 'DB_PASS') {
    $v = [Environment]::GetEnvironmentVariable($name, 'Process')
    if (-not $v) { $v = [Environment]::GetEnvironmentVariable($name, 'User') }
    if (-not $v) { throw "Thiếu biến môi trường $name (tài khoản SQL Server). Đặt trong System Properties > Environment Variables rồi mở lại terminal/Visual Studio." }
}
Write-Host "OK: DB_USER / DB_PASS đã có." -ForegroundColor Green

dotnet tool restore | Out-Null

$secrets = dotnet user-secrets list --project src/Chobay.Api 2>$null
if (-not ($secrets -match 'Jwt:Key')) {
    $bytes = New-Object byte[] 48
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String($bytes)) --project src/Chobay.Api | Out-Null
    Write-Host "OK: đã tạo Jwt:Key ngẫu nhiên trong user-secrets." -ForegroundColor Green
} else {
    Write-Host "OK: Jwt:Key đã có trong user-secrets." -ForegroundColor Green
}

dotnet build Chobay.slnx -v q
Write-Host "Xong. Chạy scripts/run-dev.ps1 để bật API + Web (DB ChobayDB tự migrate + seed lần đầu)." -ForegroundColor Cyan
