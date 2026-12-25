@echo off
setlocal
cd /d "%~dp0"
set "MODE=--self-contained false"
if /i "%~1"=="standalone" set "MODE=--self-contained true -p:IncludeNativeLibrariesForSelfExtract=true"
if not "%~1"=="" if /i not "%~1"=="standalone" (
  echo Usage: build.bat [standalone]
  exit /b 2
)
dotnet publish ToneDock.csproj -c Release -r win-x64 %MODE% -p:PublishSingleFile=true -p:DebugType=None -o dist
if errorlevel 1 exit /b 1
echo Ready: dist\ToneDock.exe
