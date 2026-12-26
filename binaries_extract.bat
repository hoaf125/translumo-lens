@echo off
:: Prebuild step: puts the Python runtime and OCR/scoring models into the build output directory (first argument).
setlocal

set "componentsVersion=v.1.0.0"
set "downloadUrl=https://github.com/ramjke/Translumo/releases/download/v.0.8.5/_components_%componentsVersion%.zip"
set "zipFile=%~dp0components.zip"
set "targetPath=%~1"
:: Written only after a complete extraction, so an interrupted one is repeated on the next build
set "marker=%targetPath%components_%componentsVersion%.installed"
:: Both tools ship with Windows; full paths avoid picking up incompatible ones (e.g. GNU tar) from PATH
set "curl=%SystemRoot%\System32\curl.exe"
set "tar=%SystemRoot%\System32\tar.exe"

if "%targetPath%"=="" (
    echo binaries_extract.bat: target directory is not specified
    exit /b 1
)

if exist "%marker%" (
    echo Prebuild: Python and models are already installed, skipped.
    exit /b 0
)

if not exist "%targetPath%" mkdir "%targetPath%"

if exist "%zipFile%" (
    call :Extract && exit /b 0
    echo Prebuild: components.zip is corrupted, downloading it again...
    del "%zipFile%"
)

call :Download || exit /b 1
call :Extract && exit /b 0
echo Prebuild: error: failed to extract components.zip
exit /b 1

:Download
echo Prebuild: Downloading Python and models, about 400 MB...
"%curl%" -fL --retry 3 --connect-timeout 30 --speed-limit 1024 --speed-time 60 -sS -o "%zipFile%.part" "%downloadUrl%"
if errorlevel 1 (
    echo Prebuild: error: failed to download %downloadUrl%
    if exist "%zipFile%.part" del "%zipFile%.part"
    exit /b 1
)
move /y "%zipFile%.part" "%zipFile%" >nul
exit /b %errorlevel%

:Extract
echo Prebuild: Extracting Python and models...
:: The dot is needed because a trailing backslash would escape the closing quote
"%tar%" -xf "%zipFile%" -C "%targetPath%." --exclude "models/tessdata"
if errorlevel 1 exit /b 1
echo done>"%marker%"
exit /b 0
