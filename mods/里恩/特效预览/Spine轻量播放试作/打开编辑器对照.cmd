@echo off
setlocal
cd /d "%~dp0" || exit /b 1
node preview.mjs
if errorlevel 1 pause
