@echo off
cd /d "%~dp0"
where dotnet >nul 2>&1
if errorlevel 1 (
  echo Install .NET 8 SDK first.
  pause
  exit /b 1
)
if "%~1"=="" (
  dotnet run --project SimpleCpuEmulator.csproj --artifacts-path "%~dp0bin\launcher" -p:UseAppHost=false -- --interactive
) else (
  dotnet run --project SimpleCpuEmulator.csproj --artifacts-path "%~dp0bin\launcher" -p:UseAppHost=false -- %*
)
set "result=%errorlevel%"
if not "%result%"=="0" pause
exit /b %result%
