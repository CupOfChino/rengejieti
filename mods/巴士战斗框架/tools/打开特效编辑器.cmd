@echo off
setlocal
node.exe -e "process.exit(Number(process.versions.node.split('.')[0]) >= 20 ? 0 : 1)" >nul 2>&1
if errorlevel 1 (
  echo Node.js 20 or newer is required. Add node.exe to PATH and try again.
  pause
  exit /b 1
)
node.exe "%~dp0vfx-editor\server.mjs"
if errorlevel 1 pause
