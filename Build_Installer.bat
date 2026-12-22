@echo off
chcp 65001 >nul
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Build_Installer.ps1"
if errorlevel 1 pause
