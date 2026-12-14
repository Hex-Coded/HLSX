@echo off
setlocal EnableExtensions DisableDelayedExpansion
for %%I in ("%~dp0..") do set "ROOT=%%~fI"
set "OUT=%ROOT%\artifacts\native\linux-x64"
set "IMAGEFILE=%OUT%\build-image.txt"
set "VOLUME=hlsx-dxc-1-9-2602-24-linux-release-no-zlib-v1"
if not exist "%OUT%" mkdir "%OUT%" || goto failed
docker info >nul 2>&1
if errorlevel 1 (
    echo Docker Desktop must be running in Linux container mode.
    goto failed
)
if not exist "%IMAGEFILE%" goto resolveimage
set "DXC_IMAGE="
set /p DXC_IMAGE=<"%IMAGEFILE%"
if defined DXC_IMAGE goto build
:resolveimage
docker pull --platform linux/amd64 quay.io/pypa/manylinux_2_28_x86_64 || goto failed
docker image inspect --format "{{index .RepoDigests 0}}" quay.io/pypa/manylinux_2_28_x86_64 > "%IMAGEFILE%" || goto failed
set /p DXC_IMAGE=<"%IMAGEFILE%"
if not defined DXC_IMAGE goto failed
:build
docker volume create "%VOLUME%" || goto failed
docker run --rm --platform linux/amd64 --mount "type=bind,source=%~dp0BuildLinuxDxcRelease.sh,target=/build-release.sh,readonly" --mount "type=bind,source=%OUT%,target=/out" --mount "type=volume,source=%VOLUME%,target=/work" -e DXC_WORK_DIR=/work "%DXC_IMAGE%" bash /build-release.sh
if errorlevel 1 goto failed
echo.
echo Release candidate created in "%OUT%".
echo Build cache retained in Docker volume "%VOLUME%".
pause
exit /b 0
:failed
echo.
echo Build failed. If compilation started, the Docker volume retains the build tree for retry.
pause
exit /b 1
