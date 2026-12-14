@echo off
call "%~dp0BuildLinuxSlangRelease.bat" --package-only
exit /b %errorlevel%
