@echo off
rem Empaqueta una entrega ICIP en .rar (DWG + Word + PDF) - Ing. Leonard Natividad
rem Uso: escribir en D:\MCP\entrega.txt la ruta completa de la carpeta de entrega
rem      (p. ej. D:\ICIP\...\TAREA_CIVIL 3D_AVANZADO_S10_NATIVIDAD_OBREGON) y ejecutar este .bat.
rem Desde Civil 3D: (startapp "cmd.exe" "/c D:\\MCP\\civil3d2025-mcp-sacred-ln\\_leonard\\entregar-rar.bat")
rem Crea <carpeta>.rar al lado de la carpeta. No borra nada. Log en D:\MCP\entrega.log
setlocal
set /p C=<"D:\MCP\entrega.txt"
for %%I in ("%C%") do (set "P=%%~dpI" & set "N=%%~nxI")
set "RAR=C:\Program Files\WinRAR\Rar.exe"
if not exist "%RAR%" set "RAR=C:\Program Files (x86)\WinRAR\Rar.exe"
if not exist "%RAR%" (echo ERROR: no se encontro WinRAR> "D:\MCP\entrega.log" & exit /b 1)
cd /d "%P%"
"%RAR%" a -m5 -y -x*.bak -x*.dwl -x*.dwl2 "%N%.rar" "%N%\*.dwg" "%N%\*.docx" "%N%\*.pdf" > "D:\MCP\entrega.log" 2>&1
echo codigo %errorlevel% >> "D:\MCP\entrega.log"
for %%F in ("%N%.rar") do echo bytes %%~zF >> "D:\MCP\entrega.log"
