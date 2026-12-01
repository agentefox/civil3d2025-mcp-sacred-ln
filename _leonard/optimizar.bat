@echo off
title Optimizar Civil3D-MCP - Ing. Leonard Natividad
call "%~dp0..\build.bat" < nul
for /d %%P in ("%LOCALAPPDATA%\Packages\Claude_*") do (
  if exist "%%P\LocalCache\Roaming\Claude" (
    copy /y "%%P\LocalCache\Roaming\Claude\claude_desktop_config.json" "%%P\LocalCache\Roaming\Claude\claude_desktop_config.json.bak" >nul 2>&1
    "C:\Program Files\nodejs\node.exe" "%~dp0registrar-claude.cjs" "%%P\LocalCache\Roaming\Claude\claude_desktop_config.json" "C:\Program Files\nodejs\node.exe" "D:\MCP\civil3d2025-mcp-sacred-ln\build\index.js" >> "D:\MCP\build-log-config.txt" 2>&1
  )
)
if exist "%APPDATA%\Claude" "C:\Program Files\nodejs\node.exe" "%~dp0registrar-claude.cjs" "%APPDATA%\Claude\claude_desktop_config.json" "C:\Program Files\nodejs\node.exe" "D:\MCP\civil3d2025-mcp-sacred-ln\build\index.js" >> "D:\MCP\build-log-config.txt" 2>&1
echo listo >> "D:\MCP\build-log-config.txt"
