@echo off
setlocal
cd /d "%~dp0"
dotnet publish crystalis_app\Crystalis.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -o dist
if errorlevel 1 exit /b 1
dotnet publish crystalis_app\Crystalis.csproj -c Release -r win-x64 --self-contained false -p:PublishReadyToRun=true -p:PublishReadyToRunComposite=false -p:DebugType=None -o dist\Fast
if errorlevel 1 exit /b 1
dotnet msbuild tools\CleanBuilds.proj -nologo
if errorlevel 1 exit /b 1
echo Built dist\Crystalis.exe and dist\Fast\Crystalis.exe
