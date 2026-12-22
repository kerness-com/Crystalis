@echo off
setlocal
cd /d "%~dp0"
if not exist "dist\Crystalis.exe" (
    call build.bat
    if errorlevel 1 exit /b 1
)
if exist "dist\Fast\Crystalis.exe" if exist "%ProgramFiles%\dotnet\shared\Microsoft.WindowsDesktop.App\8.*" (
    start "" "%~dp0dist\Fast\Crystalis.exe" %*
    exit /b
)
start "" "%~dp0dist\Crystalis.exe" %*

