@echo off
chcp 65001 >nul
title NOVA VPN DPI BYPASS — Local Tester
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0NOVA-DPI-TESTER.ps1"
if errorlevel 1 (
  echo.
  echo NOVA DPI Tester завершился с ошибкой.
  pause
)
