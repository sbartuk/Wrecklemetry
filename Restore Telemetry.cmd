@echo off
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File "%~dp0LocalTelemetry.ps1" -Mode Restore
pause
