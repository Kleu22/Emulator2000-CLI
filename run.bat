@echo off
cd /d "%~dp0"
dotnet run -- %*
if not "%~1"=="" exit /b %errorlevel%
pause
