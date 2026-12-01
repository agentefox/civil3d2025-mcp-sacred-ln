@echo off
rem Baja la ultima version desde GitHub, compila, firma e instala - Ing. Leonard Natividad
cd /d "%~dp0.."
git pull --ff-only || (echo ERROR en git pull & pause & exit /b 1)
call npm.cmd run version:sync
call "%~dp0build.bat"
