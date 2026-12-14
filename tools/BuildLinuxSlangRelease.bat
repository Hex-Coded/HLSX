@echo off
setlocal EnableExtensions DisableDelayedExpansion
for %%I in ("%~dp0..") do set "ROOT=%%~fI"
set "NATIVE=%ROOT%\artifacts\native"
set "OUT=%NATIVE%\linux-x64"
set "PATCH=%ROOT%\native\slang\patches\slang-2026.14.1-hlsx.patch"
set "IMAGEFILE=%OUT%\build-image.txt"
set "VOLUME=hlsx-slang-2026-14-1-metal-linux-v1"
set "HLSX_SLANG_PACKAGE_ONLY=0"
if /I "%~1"=="--package-only" set "HLSX_SLANG_PACKAGE_ONLY=1"
if not exist "%PATCH%" (
    echo Missing patch: "%PATCH%"
    goto failed
)
if not exist "%OUT%\hlsx-dxc-1.9.2602.24-linux-x64-glibc-2.28.tar.gz" (
    echo Missing previously qualified Linux DXC archive in "%OUT%".
    goto failed
)
docker info >nul 2>&1
if errorlevel 1 (
    echo Start Docker Desktop in Linux container mode and run this file again.
    goto failed
)
if not exist "%IMAGEFILE%" (
    echo Missing recorded DXC build image: "%IMAGEFILE%"
    goto failed
)
set "IMAGE="
set /p IMAGE=<"%IMAGEFILE%"
if not defined IMAGE goto failed
if "%HLSX_SLANG_PACKAGE_ONLY%"=="1" (
    docker volume inspect "%VOLUME%" >nul 2>&1 || goto failed
) else (
    docker volume create "%VOLUME%" || goto failed
)
docker run --rm --platform linux/amd64 -e HLSX_SLANG_PACKAGE_ONLY --mount "type=bind,source=%~dp0BuildLinuxSlangRelease.sh,target=/build-release.sh,readonly" --mount "type=bind,source=%PATCH%,target=/input.patch,readonly" --mount "type=bind,source=%OUT%,target=/out" --mount "type=volume,source=%VOLUME%,target=/work" "%IMAGE%" bash -c "set -o pipefail; bash /build-release.sh 2>&1 | tee /out/slang-build.log"
if errorlevel 1 goto failed
echo.
echo Linux Slang release candidate: "%OUT%\hlsx-slang-2026.14.1-linux-x64-glibc-2.28.tar.gz"
echo Build cache retained in Docker volume "%VOLUME%".
pause
exit /b 0
:failed
echo.
echo Build failed. See the console and "%OUT%\slang-build.log" if present.
echo The build cache is retained for retry. No installed HLSX runtime was changed.
pause
exit /b 1
