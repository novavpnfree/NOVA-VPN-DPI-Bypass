# NOVA VPN DPI BYPASS — local Windows tester
# Tests official GoodbyeDPI modes against only the services selected on the website.
# No drivers, binaries, DNS settings, or Windows services are installed or changed.

$ErrorActionPreference = "Stop"
$scriptRoot = $PSScriptRoot
$settingsPath = Join-Path $scriptRoot "NOVA-DPI-SETTINGS.json"
$resultsPath = Join-Path $scriptRoot "NOVA-DPI-RESULTS.json"
$domainsPath = Join-Path $scriptRoot "NOVA-DOMAINS.txt"
$bestCmdPath = Join-Path $scriptRoot "NOVA-BEST-PROFILE.cmd"

function Write-Info([string]$Message) { Write-Host "[NOVA] $Message" -ForegroundColor Cyan }
function Write-Warn([string]$Message) { Write-Host "[NOVA] $Message" -ForegroundColor Yellow }
function Write-Fail([string]$Message) {
    Write-Host "[NOVA] $Message" -ForegroundColor Red
    Read-Host "Нажми Enter для выхода" | Out-Null
    exit 1
}

# GoodbyeDPI uses WinDivert and requires Administrator privileges.
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
$principal = New-Object Security.Principal.WindowsPrincipal($identity)
if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    Write-Info "Запрашиваю права администратора для сетевого тестирования…"
    $argumentLine = '-NoProfile -ExecutionPolicy Bypass -File "' + $PSCommandPath + '"'
    try {
        Start-Process -FilePath "powershell.exe" -Verb RunAs -ArgumentList $argumentLine -WorkingDirectory $scriptRoot | Out-Null
    } catch {
        Write-Fail "Не удалось запросить права администратора."
    }
    exit
}

if (-not (Test-Path -LiteralPath $settingsPath)) {
    Write-Fail "Не найден NOVA-DPI-SETTINGS.json. Сначала выбери провайдера и сервисы на сайте и скачай файл настроек в эту папку."
}

$binaryPath = Join-Path $scriptRoot "goodbyedpi.exe"
if (-not (Test-Path -LiteralPath $binaryPath)) {
    $binaryPath = Join-Path $scriptRoot "GoodbyeDPI.exe"
}
if (-not (Test-Path -LiteralPath $binaryPath)) {
    Write-Fail "Не найден goodbyedpi.exe. Распакуй официальный комплект GoodbyeDPI и положи NOVA-DPI-TESTER.ps1, NOVA-DPI-SETTINGS.json и BAT рядом с goodbyedpi.exe и файлами WinDivert."
}

try {
    $settings = Get-Content -LiteralPath $settingsPath -Raw -Encoding UTF8 | ConvertFrom-Json
} catch {
    Write-Fail "Файл настроек повреждён или содержит неверный JSON."
}

$serviceCatalog = [ordered]@{
    youtube = @{
        name = "YouTube"
        domains = @("youtube.com","youtu.be","googlevideo.com","ytimg.com","youtubei.googleapis.com","youtube.googleapis.com")
        url = "https://www.youtube.com/generate_204"
    }
    telegram = @{
        name = "Telegram"
        domains = @("telegram.org","t.me","telegra.ph","telegram.me","telegram.dog","web.telegram.org")
        url = "https://telegram.org/"
    }
    discord = @{
        name = "Discord"
        domains = @("discord.com","discord.gg","discord.media","discordapp.com","discordapp.net","discordcdn.com")
        url = "https://discord.com/api/v9/gateway"
    }
    google = @{
        name = "Google"
        domains = @("google.com","googleapis.com","gstatic.com")
        url = "https://www.google.com/generate_204"
    }
    whatsapp = @{
        name = "WhatsApp"
        domains = @("whatsapp.com","whatsapp.net")
        url = "https://web.whatsapp.com/"
    }
    tiktok = @{
        name = "TikTok"
        domains = @("tiktok.com","tiktokcdn.com","tiktokv.com")
        url = "https://www.tiktok.com/"
    }
    roblox = @{
        name = "Roblox"
        domains = @("roblox.com","rbxcdn.com")
        url = "https://www.roblox.com/"
    }
    steam = @{
        name = "Steam"
        domains = @("steampowered.com","steamcommunity.com","steamstatic.com")
        url = "https://store.steampowered.com/"
    }
}

$selected = @($settings.services | ForEach-Object { [string]$_ } | Where-Object { $serviceCatalog.Contains($_) } | Select-Object -Unique)
if ($selected.Count -eq 0) {
    Write-Fail "В настройках нет поддерживаемых сервисов. Вернись на сайт и выбери хотя бы один сервис."
}
$provider = [string]$settings.provider
if ([string]::IsNullOrWhiteSpace($provider)) { $provider = "Не указан" }

$domainList = New-Object System.Collections.Generic.List[string]
foreach ($serviceId in $selected) {
    foreach ($domain in $serviceCatalog[$serviceId].domains) {
        if (-not $domainList.Contains($domain)) { $domainList.Add($domain) }
    }
}
$domainList | Set-Content -LiteralPath $domainsPath -Encoding ASCII

$targets = @()
foreach ($serviceId in $selected) {
    $entry = $serviceCatalog[$serviceId]
    $targets += [pscustomobject]@{
        id = $serviceId
        name = $entry.name
        url = $entry.url
    }
}

$curlPath = (Get-Command "curl.exe" -ErrorAction SilentlyContinue).Source
if (-not $curlPath) { Write-Fail "Не найден curl.exe. Используй актуальную Windows 10/11 с системным curl.exe." }

function Test-Targets([string]$Label) {
    $serviceResults = @()
    $okCount = 0
    $latencies = @()

    foreach ($target in $targets) {
        $timer = [System.Diagnostics.Stopwatch]::StartNew()
        $output = & $curlPath -L --connect-timeout 3 --max-time 6 --silent --show-error --output "NUL" --write-out "%{http_code}|%{time_total}" $target.url 2>$null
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

        # Any HTTP response (including 401/403) proves that DNS, TCP and TLS reached the service.
        $reachable = ($curlExit -eq 0 -and $httpCode -match "^[1-5][0-9][0-9]$")
        if ($reachable) {
            $okCount++
            $latencies += $latency
        }
        $serviceResults += [pscustomobject]@{
            id = $target.id
            name = $target.name
            ok = $reachable
            ms = if ($reachable) { $latency } else { $null }
            http = $httpCode
        }

        $mark = if ($reachable) { "OK" } else { "НЕТ" }
        $colour = if ($reachable) { "Green" } else { "DarkYellow" }
        Write-Host ("  {0,-12} {1,-4} {2,5} ms  HTTP {3}" -f $target.name,$mark,$latency,$httpCode) -ForegroundColor $colour
    }

    $average = if ($latencies.Count -gt 0) { [math]::Round(($latencies | Measure-Object -Average).Average) } else { 999999 }
    [pscustomobject]@{
        id = $Label
        passed = $okCount
        total = $targets.Count
        percent = [math]::Round(($okCount / $targets.Count) * 100)
        avgMs = $average
        services = $serviceResults
    }
}

$tests = @()
Write-Host ""
Write-Info "Провайдер: $provider"
Write-Info ("Сервисы: " + (($targets | ForEach-Object { $_.name }) -join ", "))
Write-Info "Проверяю прямое подключение без DPI-модуля…"
$baseline = Test-Targets "direct"
$baseline | Add-Member -NotePropertyName name -NotePropertyValue "Без DPI-профиля"
$baseline | Add-Member -NotePropertyName args -NotePropertyValue @()
$tests += $baseline

if ($baseline.passed -lt $baseline.total) {
    $profiles = @(
        [pscustomobject]@{ id="mode-6"; name="NOVA Balanced 6"; args=@("-6") }
        [pscustomobject]@{ id="mode-7"; name="NOVA Balanced 7"; args=@("-7") }
        [pscustomobject]@{ id="mode-8"; name="NOVA Compatibility 8"; args=@("-8") }
        [pscustomobject]@{ id="mode-9"; name="NOVA QUIC fallback 9"; args=@("-9") }
    )

    $index = 0
    foreach ($profile in $profiles) {
        $index++
        Write-Host ""
        Write-Info ("Профиль {0}/{1}: {2} {3}" -f $index,$profiles.Count,$profile.name,($profile.args -join " "))
        $process = $null
        try {
            $argumentList = @($profile.args) + @("--blacklist", ('"' + $domainsPath + '"'))
            $process = Start-Process -FilePath $binaryPath -ArgumentList $argumentList -WorkingDirectory $scriptRoot -PassThru -NoNewWindow -ErrorAction Stop
            Start-Sleep -Milliseconds 1800

            if ($process.HasExited) {
                Write-Warn "GoodbyeDPI завершился сразу. Проверь версию, комплект WinDivert и запуск от администратора."
                $result = [pscustomobject]@{
                    id=$profile.id; name=$profile.name; args=$profile.args
                    passed=0; total=$targets.Count; percent=0; avgMs=999999
                    services=@(); error="Процесс завершился при запуске"
                }
            } else {
                $result = Test-Targets $profile.id
                $result | Add-Member -NotePropertyName name -NotePropertyValue $profile.name
                $result | Add-Member -NotePropertyName args -NotePropertyValue $profile.args
            }
            $tests += $result
        } catch {
            Write-Warn ("Не удалось запустить профиль: " + $_.Exception.Message)
            $tests += [pscustomobject]@{
                id=$profile.id; name=$profile.name; args=$profile.args
                passed=0; total=$targets.Count; percent=0; avgMs=999999
                services=@(); error=$_.Exception.Message
            }
        } finally {
            if ($process -and -not $process.HasExited) {
                try { Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue } catch {}
                Start-Sleep -Milliseconds 900
            }
        }
    }
} else {
    Write-Info "Все выбранные сервисы доступны без DPI-профиля. Дополнительное вмешательство не требуется."
}

$successfulTests = @($tests | Where-Object { $_.passed -gt 0 })
if ($successfulTests.Count -gt 0) {
    $best = $successfulTests | Sort-Object -Property @{Expression="passed";Descending=$true}, @{Expression="avgMs";Descending=$false} | Select-Object -First 1
} else {
    $best = [pscustomobject]@{
        id = "none"; name = "Рабочий профиль не найден"; args = @()
        passed = 0; total = $targets.Count; percent = 0; avgMs = 999999; services = @()
    }
}

if ($best.id -eq "direct") {
    @(
        "@echo off"
        "chcp 65001 >nul"
        "echo NOVA DPI: выбранные сервисы доступны без дополнительного профиля."
        "echo Не запускай GoodbyeDPI без необходимости."
        "pause"
    ) | Set-Content -LiteralPath $bestCmdPath -Encoding UTF8
} elseif ($best.id -eq "none") {
    @(
        "@echo off"
        "chcp 65001 >nul"
        "echo NOVA DPI: ни один тестовый режим не подтвердил доступность выбранных сервисов."
        "echo Проверь DNS, доступность сайтов, версию GoodbyeDPI и отчёт NOVA-DPI-RESULTS.json."
        "pause"
    ) | Set-Content -LiteralPath $bestCmdPath -Encoding UTF8
} else {
    $argsText = ($best.args -join " ")
    @(
        "@echo off"
        "chcp 65001 >nul"
        "cd /d ""%~dp0"""
        "if not exist ""%~dp0goodbyedpi.exe"" (echo Не найден goodbyedpi.exe & pause & exit /b 1)"
        """%~dp0goodbyedpi.exe"" $argsText --blacklist ""%~dp0NOVA-DOMAINS.txt"""
    ) | Set-Content -LiteralPath $bestCmdPath -Encoding UTF8
}

$resultDocument = [ordered]@{
    app = "NOVA VPN DPI BYPASS"
    version = "0.1.0"
    engine = "GoodbyeDPI"
    provider = $provider
    testedAt = (Get-Date).ToUniversalTime().ToString("o")
    services = $selected
    bestProfile = [ordered]@{
        id = $best.id
        name = $best.name
        args = @($best.args)
        passed = $best.passed
        total = $best.total
        percent = $best.percent
        avgMs = if ($best.avgMs -eq 999999) { $null } else { $best.avgMs }
    }
    tests = @($tests)
    note = "Проверка оценивает доступность HTTPS-узлов в момент теста. Результат зависит от DNS, маршрута, нагрузки и версии GoodbyeDPI."
}
$resultDocument | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $resultsPath -Encoding UTF8

Write-Host ""
Write-Host "━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━" -ForegroundColor DarkGray
Write-Info ("ЛУЧШИЙ РЕЗУЛЬТАТ: {0}" -f $best.name)
Write-Info ("Доступно сервисов: {0}/{1} ({2}%)" -f $best.passed,$best.total,$best.percent)
if ($best.avgMs -ne 999999) { Write-Info ("Среднее время успешных проверок: {0} мс" -f $best.avgMs) }
Write-Info "Сохранено:"
Write-Host "  NOVA-DPI-RESULTS.json"
Write-Host "  NOVA-BEST-PROFILE.cmd"
Write-Host "  NOVA-DOMAINS.txt"
Write-Warn "Профиль не включается автоматически. Проверь отчёт, затем при необходимости запусти NOVA-BEST-PROFILE.cmd от имени администратора."
Write-Warn "Если сеть работает хуже или появились проблемы, закрой консоль GoodbyeDPI и удали профиль из автозапуска, если добавлял его вручную."
Read-Host "Нажми Enter для выхода" | Out-Null
