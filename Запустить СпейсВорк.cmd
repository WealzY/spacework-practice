@echo off
setlocal
chcp 65001 >nul
pushd "%~dp0СпейсВорк\WinForms" || exit /b 1
set "app=bin\Release\net10.0-windows\SpaceWork.WinForms.exe"
if exist "%app%" goto ready
set "DOTNET_CLI_HOME=%~dp0СпейсВорк\.dotnet"
set "NUGET_HTTP_CACHE_PATH=%~dp0СпейсВорк\.nuget\http-cache"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
echo Собираю СпейсВорк. Для первой сборки нужен .NET 10 SDK.
dotnet build SpaceWork.WinForms.csproj -c Release
if not errorlevel 1 goto ready
popd
pause
exit /b 1
:ready
start "" "%app%"
popd
endlocal
