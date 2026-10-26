@echo off
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0start_csharp_test.ps1"
if errorlevel 1 pause
