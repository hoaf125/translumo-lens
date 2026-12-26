@echo off
:: Runs Translumo from source, building it first when needed.
::   mytranslumo.bat         build only if something is missing, then run
::   mytranslumo.bat build   always rebuild (use after changing code), then run
setlocal

set "root=%~dp0"
set "appDir=%root%src\Translumo\bin\Debug\net8.0-windows10.0.19041.0\win-x64"
set "app=%appDir%\Translumo.exe"

if /i "%~1"=="build" goto Build
if not exist "%app%" goto Build
:: Written by binaries_extract.bat once Python and the models are completely installed
if not exist "%appDir%\components_*.installed" goto Build
goto Run

:Build
echo Building Translumo. The first build downloads about 400 MB...
dotnet build "%root%Translumo.sln"
if errorlevel 1 (
    echo.
    echo Build failed. If Translumo is already running, close it and try again.
    pause
    exit /b 1
)

:Run
start "" /D "%appDir%" "%app%"
