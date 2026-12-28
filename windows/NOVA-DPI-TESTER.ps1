# NOVA VPN DPI BYPASS — local connection diagnostics
# This module measures normal HTTPS reachability only.
# It does not change traffic, launch filters, install drivers, or require Administrator access.

$ErrorActionPreference = "Stop"
$scriptRoot = $PSScriptRoot
$settingsPath = Join-Path $scriptRoot "NOVA-DPI-SETTINGS.json"
$resultsPath = Join-Path $scriptRoot "NOVA-DPI-RESULTS.json"
$reportPath = Join-Path $scriptRoot "NOVA-NETWORK-REPORT.txt"

function Write-Info([string]$Message) { Write-Host "[NOVA] $Message" -ForegroundColor Cyan }
function Write-Warn([string]$Message) { Write-Host "[NOVA] $Message" -ForegroundColor Yellow }
function Write-Fail([string]$Message) {
    Write-Host "[NOVA] $Message" -ForegroundColor Red
    Read-Host "Нажми Enter для выхода" | Out-Null
    exit 1
}

if (-not (Test-Path -LiteralPath $settingsPath)) {
    Write-Fail "Не найден NOVA-DPI-SETTINGS.json. Сначала выбери провайдера и сервисы на сайте и скачай файл настроек в эту папку."
}

try {
    $settings = Get-Content -LiteralPath $settingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
} catch {
    Write-Fail "Файл настроек повреждён или содержит неверный JSON."
}

$serviceCatalog = [ordered]@{
    youtube = @{
        name = "YouTube"
        urls = @("https://www.youtube.com/generate_204","https://youtu.be/")
    }
    telegram = @{
        name = "Telegram"
        urls = @("https://telegram.org/","https://web.telegram.org/")
    }
    discord = @{
        name = "Discord"
        urls = @("https://discord.com/api/v9/gateway","https://discord.gg/")
    }
    google = @{
        name = "Google"
        urls = @("https://www.google.com/generate_204","https://www.googleapis.com/")
    }
    whatsapp = @{
        name = "WhatsApp"
        urls = @("https://web.whatsapp.com/","https://www.whatsapp.com/")
    }
    tiktok = @{
        name = "TikTok"
        urls = @("https://www.tiktok.com/","https://www.tiktokcdn.com/")
    }
    roblox = @{
        name = "Roblox"
        urls = @("https://www.roblox.com/","https://www.rbxcdn.com/")
    }
    steam = @{
        name = "Steam"
        urls = @("https://store.steampowered.com/","https://steamcommunity.com/")
    }
}

$selected = @($settings.services | ForEach-Object { [string]$_ } | Where-Object { $serviceCatalog.Contains($_) } | Select-Object -Unique)
if ($selected.Count -eq 0) {
    Write-Fail "В настройках нет поддерживаемых сервисов. Вернись на сайт и выбери хотя бы один сервис."
}
$provider = [string]$settings.provider
if ([string]::IsNullOrWhiteSpace($provider)) { $provider = "Не указан" }

$curlPath = (Get-Command "curl.exe" -ErrorAction SilentlyContinue).Source
if (-not $curlPath) { Write-Fail "Не найден curl.exe. Используй актуальную Windows 10/11 с системным curl.exe." }

function Test-Endpoint([string]$Url) {
    $timer = [System.Diagnostics.Stopwatch]::StartNew()
    $output = & $curlPath -L --connect-timeout 3 --max-time 6 --silent --show-error --output "NUL" --write-out "%{http_code}|%{time_total}" $Url 2>$null
    $curlExit = $LASTEXITCODE
    $timer.Stop()

    $httpCode = "000"
    $latency = [math]::Round($timer.Elapsed.TotalMilliseconds)
    if ($output) {
        $parts = ([string]$output).Trim() -split "\|", 2
        if ($parts.Count -ge 1 -and $parts[0]) { $httpCode = $parts[0] }
        if ($parts.Count -ge 2) {
            $seconds = 0.0
            if ([double]::TryParse($parts[1], [Globalization.NumberStyles]::Float, [Globalization.CultureInfo]::InvariantCulture, [ref]$seconds)) {
                $latency = [math]::Round($seconds * 1000)
            }
        }
    }
    [pscustomobject]@{
        ok = ($curlExit -eq 0 -and $httpCode -match "^[1-5][0-9][0-9]$")
        ms = $latency
        http = $httpCode
        url = $Url
    }
}

Write-Host ""
Write-Info "NOVA — диагностика обычного HTTPS-подключения"
Write-Info "Провайдер: $provider"
Write-Info ("Сервисы: " + (($selected | ForEach-Object { $serviceCatalog[$_].name }) -join ", "))
Write-Info "Сетевые настройки не меняются. Проверяются только выбранные публичные HTTPS-адреса."
Write-Host ""

$serviceResults = @()
$successfulTimes = @()
$passedCount = 0

foreach ($serviceId in $selected) {
    $entry = $serviceCatalog[$serviceId]
    Write-Info ("Проверка: " + $entry.name)
    $endpointResults = @()
    foreach ($url in $entry.urls) {
        $endpoint = Test-Endpoint $url
        $endpointResults += $endpoint
        $mark = if ($endpoint.ok) { "OK" } else { "НЕТ" }
        $colour = if ($endpoint.ok) { "Green" } else { "DarkYellow" }
        Write-Host ("  {0,-4} {1,5} ms  HTTP {2}  {3}" -f $mark,$endpoint.ms,$endpoint.http,$url) -ForegroundColor $colour
        if ($endpoint.ok) { $successfulTimes += $endpoint.ms }
    }
    $serviceOk = (@($endpointResults | Where-Object { $_.ok }).Count -gt 0)
    if ($serviceOk) { $passedCount++ }
    $serviceResults += [pscustomobject]@{
        id = $serviceId
        name = $entry.name
        ok = $serviceOk
        ms = if ($serviceOk) {
            $goodTimes = @($endpointResults | Where-Object { $_.ok } | ForEach-Object { $_.ms })
            [math]::Round(($goodTimes | Measure-Object -Average).Average)
        } else { $null }
        endpoints = $endpointResults
    }
}

$average = if ($successfulTimes.Count -gt 0) { [math]::Round(($successfulTimes | Measure-Object -Average).Average) } else { $null }
$percent = [math]::Round(($passedCount / $selected.Count) * 100)
$test = [pscustomobject]@{
    id = "direct"
    name = "Обычное HTTPS-подключение"
    passed = $passedCount
    total = $selected.Count
    percent = $percent
    avgMs = $average
    args = @()
    services = $serviceResults
}
$testedAt = (Get-Date).ToUniversalTime().ToString("o")

$resultDocument = [ordered]@{
    app = "NOVA VPN DPI BYPASS"
    version = "0.1.0"
    engine = "Windows curl.exe diagnostics"
    provider = $provider
    testedAt = $testedAt
    services = $selected
    bestProfile = [ordered]@{
        id = "direct"
        name = "Обычное HTTPS-подключение"
        args = @()
        passed = $passedCount
        total = $selected.Count
        percent = $percent
        avgMs = $average
    }
    tests = @($test)
    note = "Отчёт показывает только доступность HTTPS-узлов при обычном подключении. DPI-параметры не подбираются и сетевой трафик не изменяется."
}
$resultDocument | ConvertTo-Json -Depth 9 | Set-Content -LiteralPath $resultsPath -Encoding UTF8

$lines = @(
    "NOVA VPN DPI BYPASS — Network Report"
    "Provider: $provider"
    "Tested UTC: $testedAt"
    "Reachable services: $passedCount/$($selected.Count) ($percent%)"
    "Average successful HTTPS response: $average ms"
    ""
)
foreach ($service in $serviceResults) {
    $status = if ($service.ok) { "AVAILABLE" } else { "NO RESPONSE" }
    $lines += ("{0}: {1} ({2} ms)" -f $service.name,$status,$service.ms)
    foreach ($endpoint in $service.endpoints) {
        $lines += ("  HTTP {0} | {1} ms | {2}" -f $endpoint.http,$endpoint.ms,$endpoint.url)
    }
}
$lines += ""
$lines += "This report measures normal HTTPS reachability only. It does not test or apply DPI bypass settings."
$lines | Set-Content -LiteralPath $reportPath -Encoding UTF8

Write-Host ""
Write-Host "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━" -ForegroundColor DarkGray
Write-Info ("Доступно сервисов: {0}/{1} ({2}%)" -f $passedCount,$selected.Count,$percent)
if ($null -ne $average) { Write-Info ("Среднее время успешных HTTPS-ответов: {0} мс" -f $average) }
Write-Info "Сохранено:"
Write-Host "  NOVA-DPI-RESULTS.json"
Write-Host "  NOVA-NETWORK-REPORT.txt"
Write-Warn "Это диагностика соединения. Она не включает обход DPI и не меняет параметры сети."
Read-Host "Нажми Enter для выхода" | Out-Null
