@echo off
title Reinicio Civil3D-MCP - Ing. Leonard Natividad
rem Compila el MCP, espera a que Civil 3D se cierre (max 40 s, luego lo finaliza) y lo reabre con el ultimo dibujo.
call "%~dp0..\build.bat" < nul
set /a n=0
:espera
tasklist /FI "IMAGENAME eq acad.exe" | find /I "acad.exe" >nul || goto abrir
set /a n+=1
if %n% GEQ 20 (taskkill /F /IM acad.exe >nul 2>&1 & timeout /t 3 /nobreak >nul & goto abrir)
timeout /t 2 /nobreak >nul
goto espera
:abrir
set /p DWG=<"D:\MCP\ultimo-dwg.txt"
start "" "C:\Program Files\Autodesk\AutoCAD 2025\acad.exe" /ld "C:\Program Files\Autodesk\AutoCAD 2025\AecBase.dbx" /p "<<C3D_Metric>>" /product C3D /language en-US "%DWG%"
