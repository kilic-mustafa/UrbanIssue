@echo off
setlocal
cd /d "%~dp0"
title UrbanIssue
if exist "%ProgramW6432%\dotnet\dotnet.exe" set "PATH=%ProgramW6432%\dotnet;%PATH%"
where dotnet >nul 2>nul || goto :sdk
dotnet --version || goto :sdk
if not exist "UrbanIssue.Web\appsettings.Development.json" if not defined ConnectionStrings__Default goto :config
set "ASPNETCORE_ENVIRONMENT=Development"
set "Database__MigrateOnStartup=true"
set "Urban__LocalPostgres=true"
set "Urban__OpenBrowser=true"
set "ASPNETCORE_URLS=http://localhost:5106"
echo Checking for a running UrbanIssue instance...
powershell.exe -NoProfile -NonInteractive -Command ^
  "$ErrorActionPreference = 'Stop';" ^
  "$target = [IO.Path]::GetFullPath((Join-Path $PWD 'UrbanIssue.Web\bin\Debug\net10.0\UrbanIssue.Web.exe'));" ^
  "$session = [Diagnostics.Process]::GetCurrentProcess().SessionId;" ^
  "foreach ($app in [Diagnostics.Process]::GetProcessesByName('UrbanIssue.Web')) {" ^
  "  if ($app.SessionId -ne $session -or $app.HasExited) { continue };" ^
  "  try {" ^
  "    $null = $app.Handle;" ^
  "    if ($app.MainModule.FileName -ne $target) { continue };" ^
  "    Write-Host ('Restarting UrbanIssue (PID ' + $app.Id + ')...');" ^
  "    $app.Kill();" ^
  "    if (-not $app.WaitForExit(10000)) { throw 'UrbanIssue did not exit in time.' }" ^
  "  } catch { if (-not $app.HasExited) { throw } } finally { $app.Dispose() }" ^
  "}"
if errorlevel 1 goto :failed
echo Building UrbanIssue...
dotnet build UrbanIssue.Web -m:1 || goto :failed
echo Checking PostgreSQL before starting UrbanIssue on %ASPNETCORE_URLS%
dotnet run --no-build --no-launch-profile --project UrbanIssue.Web
if not "%errorlevel%"=="0" goto :failed
exit /b 0
:sdk
echo Install the x64 .NET SDK required by global.json.
goto :failed
:config
echo Copy UrbanIssue.Web\appsettings.Development.example.json to appsettings.Development.json and set your PostgreSQL connection.
:failed
echo Check PostgreSQL, the connection settings and port 5106. See the error above.
pause
exit /b 1
