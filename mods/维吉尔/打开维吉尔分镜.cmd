@echo off
setlocal
cd /d "%~dp0"
node tools\preview.cjs
if errorlevel 1 pause
