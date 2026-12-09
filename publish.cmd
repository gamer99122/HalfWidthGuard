@echo off
rem Stop the running app, publish to ..\HalfWidthGuard_App, then start it again.
set "APP=%~dp0..\HalfWidthGuard_App"

taskkill /F /IM HalfWidthGuard.exe >nul 2>&1
dotnet publish "%~dp0HalfWidthGuard.csproj" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o "%APP%"
if errorlevel 1 (
    echo.
    echo *** Publish FAILED. See the messages above. ***
) else (
    echo.
    echo *** Publish OK: %APP% ***
)

rem Restart even after a failure so protection is not left off.
if exist "%APP%\HalfWidthGuard.exe" start "" "%APP%\HalfWidthGuard.exe"
pause
