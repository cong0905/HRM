param(
    [string]$Serial,
    [string]$ApkPath,
    [string]$CaPath,
    [string]$AdbPath
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
if (-not $ApkPath) { $ApkPath = Join-Path $root '.demo/local-current/HRM-Android-USB.apk' }
if (-not $CaPath) { $CaPath = Join-Path $root '.demo/local-current/tls/f1f8c8ef.0' }
if (-not $AdbPath) {
    $workspaceAdb = Join-Path $root '.cache/android-t20/sdk/platform-tools/adb.exe'
    $AdbPath = if (Test-Path -LiteralPath $workspaceAdb) { $workspaceAdb } else { (Get-Command adb).Source }
}

$devices = @(& $AdbPath devices)
if ($LASTEXITCODE -ne 0) { throw 'Không đọc được danh sách thiết bị Android.' }
$connected = @($devices | Where-Object { $_ -match '^\S+\s+device\s*$' } | ForEach-Object { ($_ -split '\s+')[0] })
if (-not $Serial) {
    $phones = @($connected | Where-Object { $_ -notmatch '^emulator-\d+$' })
    if ($phones.Count -ne 1) { throw 'Hãy kết nối một điện thoại Android qua USB và cho phép USB debugging, hoặc chọn thiết bị bằng -Serial.' }
    $Serial = $phones[0]
}
if ($Serial -notin $connected) { throw 'Thiết bị được chọn chưa kết nối hoặc chưa cho phép USB debugging.' }

$apk = (Resolve-Path -LiteralPath $ApkPath).Path
$ca = (Resolve-Path -LiteralPath $CaPath).Path
@'
const https = require("node:https");
const fs = require("node:fs");
const ca = fs.readFileSync(process.argv[2]);
const request = https.get("https://127.0.0.1:3001/api/v1/access/me", { ca, timeout: 5000 }, response => {
  response.resume();
  if (response.statusCode !== 401) process.exitCode = 1;
});
request.on("timeout", () => request.destroy(new Error("HTTPS timeout")));
request.on("error", error => {
  console.error(error.code || error.message);
  process.exitCode = 1;
});
'@ | node - $ca
if ($LASTEXITCODE -ne 0) { throw 'Máy chủ HRM cục bộ chưa sẵn sàng qua HTTPS với CA của bản USB.' }

$mapping = @(& $AdbPath -s $Serial reverse --list)
if ($LASTEXITCODE -ne 0) { throw 'Không đọc được trạng thái đường kết nối USB.' }
$portMapping = @($mapping | Where-Object { $_ -match '\s+tcp:3001\s+' })
if ($portMapping -and -not ($portMapping -match '\s+tcp:3001\s+tcp:3001\s*$')) {
    throw 'Cổng 3001 của thiết bị đang được dùng cho một phiên khác.'
}

$createdMapping = -not $portMapping
if ($createdMapping) {
    & $AdbPath -s $Serial reverse --no-rebind tcp:3001 tcp:3001
    if ($LASTEXITCODE -ne 0) { throw 'Không tạo được đường kết nối USB.' }
}
try {
    & $AdbPath -s $Serial install -r $apk
    if ($LASTEXITCODE -ne 0) { throw 'Không cài được APK HRM trên thiết bị.' }
    & $AdbPath -s $Serial shell am start -W -n 'com.hrmnext.mobile/.MainActivity'
    if ($LASTEXITCODE -ne 0) { throw 'Không mở được ứng dụng HRM trên thiết bị.' }
} catch {
    if ($createdMapping) { & $AdbPath -s $Serial reverse --remove tcp:3001 }
    throw
}

'Đã mở HRM qua USB. Bạn có thể đăng nhập bằng tài khoản HRM dùng chung.'
