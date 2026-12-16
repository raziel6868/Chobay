# Chạy sau khi clone repo: kiểm tra cấu hình ConnectionStrings:MyCnn trong appsettings.json,
# khôi phục dotnet tools và build solution.
$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')

$appSettingsPath = Join-Path 'src' (Join-Path 'Chobay.Api' 'appsettings.json')
if (-not (Test-Path $appSettingsPath)) {
    throw "Không tìm thấy $appSettingsPath"
}

$appSettings = Get-Content -Path $appSettingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
$myCnn = $null
if ($appSettings.PSObject.Properties['ConnectionStrings'] -and $appSettings.ConnectionStrings.PSObject.Properties['MyCnn']) {
    $myCnn = [string]$appSettings.ConnectionStrings.MyCnn
}

if ([string]::IsNullOrWhiteSpace($myCnn)) {
    Write-Host "CHƯA CẤU HÌNH: Hãy mở $appSettingsPath và thêm ConnectionStrings:MyCnn (điền User Id / Password SQL Server)." -ForegroundColor Yellow
} elseif ($myCnn -match 'YOUR_DB_USER|YOUR_DB_PASS') {
    Write-Host "LƯU Ý: ConnectionStrings:MyCnn trong $appSettingsPath vẫn còn placeholder YOUR_DB_USER / YOUR_DB_PASS." -ForegroundColor Yellow
    Write-Host "       Hãy điền User Id và Password SQL Server của máy bạn (và chạy database/ChobayDB.sql) trước khi chạy scripts/run-dev.ps1." -ForegroundColor Yellow
} else {
    Write-Host "OK: ConnectionStrings:MyCnn trong $appSettingsPath đã được cấu hình." -ForegroundColor Green
}

dotnet tool restore | Out-Null

$hasJwtInAppSettings = $false
if ($appSettings.PSObject.Properties['Jwt'] -and $appSettings.Jwt.PSObject.Properties['Key']) {
    if (([string]$appSettings.Jwt.Key).Length -ge 32) {
        $hasJwtInAppSettings = $true
    }
}

if ($hasJwtInAppSettings) {
    Write-Host "OK: Jwt:Key đã có trong $appSettingsPath." -ForegroundColor Green
} else {
    $secrets = dotnet user-secrets list --project src/Chobay.Api 2>$null
    if (-not ($secrets -match 'Jwt:Key')) {
        $bytes = New-Object byte[] 48
        [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
        dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String($bytes)) --project src/Chobay.Api | Out-Null
        Write-Host "OK: đã tạo Jwt:Key ngẫu nhiên trong user-secrets." -ForegroundColor Green
    } else {
        Write-Host "OK: Jwt:Key đã có trong user-secrets." -ForegroundColor Green
    }
}

dotnet build Chobay.slnx -v q
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}
Write-Host "Xong. Chạy database/ChobayDB.sql trong SSMS/sqlcmd (nếu chưa có DB), rồi chạy scripts/run-dev.ps1 để bật API + Web." -ForegroundColor Cyan
