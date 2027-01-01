@echo off
title qBot - Rainmeter
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0qBotBridge.ps1" -Kur
echo.
pause
