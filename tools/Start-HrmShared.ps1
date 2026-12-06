param(
    [string]$ApiAssembly = '.demo/local-current/shared-my-performance-api/HRM.Next.Api.dll',
    [string]$WebDist = '.demo/local-current/web-my-performance-final',
    [string]$TlsKey = (Join-Path $env:LOCALAPPDATA 'HRM/shared-local-tls/localhost-key.pem'),
    [string]$TlsCa = '.demo/local-current/tls/f1f8c8ef.0',
    [string]$WindowsDirectory = 'db/src/HRM.GUI/bin/Debug/net10.0-windows',
    [ValidateRange(1024, 65535)][int]$WebPort = 3001,
    [switch]$UseLatestLocalBuilds,
    [switch]$SkipWindows,
    [switch]$AndroidUsb
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
Set-Location $root
if ($UseLatestLocalBuilds) {
    $latestApi = 'backend/src/HRM.Api/bin/Release/net10.0/HRM.Next.Api.dll'
    $latestWeb = 'web/dist'
    if (Test-Path -LiteralPath $latestApi -PathType Leaf) { $ApiAssembly = $latestApi }
    if (Test-Path -LiteralPath (Join-Path $latestWeb 'index.html') -PathType Leaf) { $WebDist = $latestWeb }
}
$windows = (Resolve-Path -LiteralPath $WindowsDirectory).Path
$desktopExe = Join-Path $windows 'HRM.GUI.exe'
$config = Get-Content -LiteralPath (Join-Path $windows 'appsettings.json') -Raw | ConvertFrom-Json
$apiOrigin = [uri]$config.HrmApi.Origin
$connection = $config.ConnectionStrings.DefaultConnection
if (-not $apiOrigin.IsAbsoluteUri -or -not $apiOrigin.IsLoopback -or $apiOrigin.Scheme -ne 'https' -or
    $apiOrigin.AbsolutePath -ne '/' -or $apiOrigin.Query -or $apiOrigin.Fragment -or $apiOrigin.UserInfo -or
    $apiOrigin.Port -eq $WebPort) {
    throw 'Cấu hình WinForms cần một địa chỉ HTTPS cục bộ cho API trên cổng riêng.'
}
if ([string]::IsNullOrWhiteSpace($connection)) { throw 'Thiếu cấu hình SQL trong appsettings.json của WinForms.' }

$api = (Resolve-Path -LiteralPath $ApiAssembly).Path
$dist = (Resolve-Path -LiteralPath $WebDist).Path
$certPath = $config.HrmApi.PinnedCertificatePath
if (-not $certPath) { throw 'Thiếu chứng chỉ HTTPS trong appsettings.json của WinForms.' }
if (-not [IO.Path]::IsPathRooted($certPath)) { $certPath = Join-Path $windows $certPath }
$cert = (Resolve-Path -LiteralPath $certPath).Path
$key = (Resolve-Path -LiteralPath $TlsKey).Path
$ca = (Resolve-Path -LiteralPath $TlsCa).Path
$webDirectory = Join-Path $root 'web'
$vite = (Resolve-Path -LiteralPath (Join-Path $webDirectory 'node_modules/vite/bin/vite.js')).Path
$node = (Get-Command node -CommandType Application | Select-Object -First 1).Source
$localDotnet = Join-Path $root '.dotnet/dotnet.exe'
$dotnet = if (Test-Path -LiteralPath $localDotnet) {$localDotnet} else {(Get-Command dotnet -CommandType Application | Select-Object -First 1).Source}
$baseUrl = "https://127.0.0.1:$WebPort"

if (-not (Test-Path -LiteralPath (Join-Path $dist 'index.html') -PathType Leaf)) { throw 'Thư mục web chưa có bản build.' }
if (-not $SkipWindows -and -not (Test-Path -LiteralPath $desktopExe -PathType Leaf)) { throw 'Chưa có bản build WinForms.' }
if ($AndroidUsb -and $WebPort -ne 3001) { throw 'APK USB cục bộ sử dụng cổng web 3001.' }

$logDirectory = Join-Path $root ".demo/local-current/launcher-$($apiOrigin.Port)-$WebPort"
New-Item -ItemType Directory -Path $logDirectory -Force | Out-Null
$started = [System.Collections.Generic.List[System.Diagnostics.Process]]::new()

function Get-ExistingHrmProcess([int]$port, [string]$executable, [string[]]$arguments) {
    $listeners = @(Get-NetTCPConnection -State Listen -LocalPort $port -ErrorAction SilentlyContinue)
    if (-not $listeners) { return $null }
    $owners = @($listeners.OwningProcess | Sort-Object -Unique)
    if ($owners.Count -ne 1 -or @($listeners | Where-Object LocalAddress -NotIn @('127.0.0.1','::1')).Count -gt 0) {
        throw "Cổng $port đang được sử dụng bởi một dịch vụ khác."
    }
    $info = Get-CimInstance Win32_Process -Filter "ProcessId=$($owners[0])"
    if (-not $info -or $info.Name -ne (Split-Path $executable -Leaf)) {
        throw "Cổng $port đang được sử dụng bởi một chương trình khác."
    }
    foreach ($argument in $arguments) {
        if (-not $info.CommandLine -or $info.CommandLine.IndexOf($argument, [StringComparison]::OrdinalIgnoreCase) -lt 0) {
            throw "Cổng $port đang phục vụ một bản HRM khác."
        }
    }
    Get-Process -Id $owners[0]
}

function Invoke-WithProcessEnvironment([hashtable]$environment, [scriptblock]$action) {
    $previous = @{}
    foreach ($entry in $environment.GetEnumerator()) {
        $keyName = [string]$entry.Key
        $previous[$keyName] = [Environment]::GetEnvironmentVariable($keyName, 'Process')
        [Environment]::SetEnvironmentVariable($keyName, [string]$entry.Value, 'Process')
    }
    try {
        & $action
    } finally {
        foreach ($entry in $previous.GetEnumerator()) {
            [Environment]::SetEnvironmentVariable($entry.Key, $entry.Value, 'Process')
        }
    }
}

function Start-HrmService($file, $arguments, $workingDirectory, $name, $environment) {
    $options = @{
        FilePath = $file
        ArgumentList = $arguments
        WorkingDirectory = $workingDirectory
        WindowStyle = 'Hidden'
        PassThru = $true
        RedirectStandardOutput = Join-Path $logDirectory "$name.log"
        RedirectStandardError = Join-Path $logDirectory "$name.err"
    }
    $process = Invoke-WithProcessEnvironment $environment { Start-Process @options }
    $started.Add($process)
    $process
}

function Wait-HrmHttps($process, [string]$url, [int]$status) {
    $check = @'
const https = require("node:https");
const fs = require("node:fs");
const { X509Certificate } = require("node:crypto");
const [url, expected, caPath, certPath] = process.argv.slice(2);
const certificate = new X509Certificate(fs.readFileSync(certPath));
const request = https.get(url, { ca: fs.readFileSync(caPath), timeout: 4000 }, response => {
  const peer = response.socket.getPeerCertificate();
  response.resume();
  if (response.statusCode !== Number(expected) || !peer.raw?.equals(certificate.raw)) process.exitCode = 1;
});
request.on("timeout", () => request.destroy(new Error("HTTPS timeout")));
request.on("error", () => { process.exitCode = 1; });
'@
    $deadline = [DateTime]::UtcNow.AddSeconds(45)
    while ([DateTime]::UtcNow -lt $deadline) {
        if ($process.HasExited) { break }
        $check | & $node - $url $status $ca $cert
        if ($LASTEXITCODE -eq 0) { return }
        Start-Sleep -Milliseconds 400
    }
    throw "Không xác minh được HTTPS tại $url. Xem nhật ký trong $logDirectory."
}

$lock = [System.Threading.Mutex]::new($false, 'Local\HrmShared-Launcher')
try {
    try { $locked = $lock.WaitOne([TimeSpan]::FromSeconds(5)) }
    catch [System.Threading.AbandonedMutexException] { $locked = $true }
    if (-not $locked) { throw 'Một lệnh khởi động HRM khác đang chạy.' }

    $apiProcess = Get-ExistingHrmProcess $apiOrigin.Port $dotnet @('"' + $api + '"')
    $preview = Get-ExistingHrmProcess $WebPort $node @(('"' + $vite + '"'), ' preview ', ('"' + $dist + '"'))
    if (-not $apiProcess) {
        $apiEnvironment = @{
            ASPNETCORE_ENVIRONMENT = 'Development'
            ASPNETCORE_URLS = $apiOrigin.GetLeftPart([UriPartial]::Authority)
            ConnectionStrings__Hrm = $connection
            Kestrel__Certificates__Default__Path = $cert
            Kestrel__Certificates__Default__KeyPath = $key
        }
        if ($config.Gemini.ApiKey) { $apiEnvironment['Gemini__ApiKey'] = $config.Gemini.ApiKey }
        $apiProcess = Start-HrmService $dotnet ('"' + $api + '"') $root 'api' $apiEnvironment
    }
    Wait-HrmHttps $apiProcess ([uri]::new($apiOrigin, '/health/ready').AbsoluteUri) 200
    if (-not $preview) {
        $webEnvironment = @{HRM_API_ORIGIN=$apiOrigin.GetLeftPart([UriPartial]::Authority); HRM_WEB_CERT=$cert; HRM_WEB_KEY=$key}
        $arguments = '"' + $vite + '" preview --host 127.0.0.1 --port ' + $WebPort + ' --strictPort --outDir "' + $dist + '"'
        $preview = Start-HrmService $node $arguments $webDirectory 'web' $webEnvironment
    }
    Wait-HrmHttps $preview "$baseUrl/login" 200
    Wait-HrmHttps $preview "$baseUrl/api/v1/access/me" 401

    if (-not $SkipWindows) {
        $desktop = Get-Process -Name 'HRM.GUI' -ErrorAction SilentlyContinue | Where-Object Path -eq $desktopExe | Select-Object -First 1
        if (-not $desktop) {
            $dotnetRoot = Split-Path $dotnet -Parent
            $winEnv = @{
                DOTNET_ROOT = $dotnetRoot
                DOTNET_ROOT_X64 = $dotnetRoot
                PATH = "$dotnetRoot;$env:PATH"
            }
            $desktop = Invoke-WithProcessEnvironment $winEnv {
                Start-Process -FilePath $desktopExe -WorkingDirectory $windows -PassThru
            }
            $started.Add($desktop)
        }
        for ($attempt = 0; $attempt -lt 40; $attempt++) {
            $desktop.Refresh()
            if ($desktop.HasExited -or $desktop.MainWindowTitle) { break }
            Start-Sleep -Milliseconds 500
        }
        if ($desktop.HasExited -or -not $desktop.MainWindowTitle) { throw 'Không tìm thấy cửa sổ WinForms.' }
        if ($started.Contains($desktop) -and $desktop.MainWindowTitle -notin @('HRM - Đăng nhập hệ thống', 'HRM Suite · Đăng nhập')) {
            throw "WinForms mở cửa sổ $($desktop.MainWindowTitle) thay vì đăng nhập."
        }
        "Windows đang mở $($desktop.MainWindowTitle)"
    }
    "Web HRM $baseUrl/login"
} catch {
    foreach ($process in $started) {
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -ErrorAction SilentlyContinue }
    }
    throw
} finally {
    if ($locked) { $lock.ReleaseMutex() }
    $lock.Dispose()
}

if ($AndroidUsb) { & (Join-Path $PSScriptRoot 'Connect-HrmAndroidUsb.ps1') -CaPath $ca }
