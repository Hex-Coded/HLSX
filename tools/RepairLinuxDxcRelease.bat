@echo off
setlocal EnableExtensions DisableDelayedExpansion
for %%I in ("%~dp0..") do set "ROOT=%%~fI"
set "OUT=%ROOT%\artifacts\native\linux-x64"
set "VOLUME=hlsx-dxc-1-9-2602-24-linux-release-no-zlib-v1"
set "DXC_IMAGE=quay.io/pypa/manylinux_2_28_x86_64@sha256:a68affc83eb85ea2d53c3ae9a72166148da53633b0a0e78b09b4ada08d958f5e"
docker info >nul 2>&1 || goto failed
docker volume inspect "%VOLUME%" >nul 2>&1 || goto failed
docker run --rm --platform linux/amd64 --mount "type=bind,source=%~dp0RepairLinuxDxcRelease.sh,target=/build-release.sh,readonly" --mount "type=bind,source=%~dp0RepairLinuxDxcRule.py,target=/repair-rule.py,readonly" --mount "type=bind,source=%OUT%,target=/out" --mount "type=volume,source=%VOLUME%,target=/work" -e DXC_WORK_DIR=/work -e HLSX_DXC_INCREMENTAL_REPAIR=1 "%DXC_IMAGE%" bash /build-release.sh
if errorlevel 1 goto failed
echo.
echo Corrected candidate created in "%OUT%". Original archive and installed runtime unchanged.
pause
exit /b 0
:failed
echo.
echo Repair stopped. Existing archives and cache retained. Send the console output.
pause
exit /b 1
