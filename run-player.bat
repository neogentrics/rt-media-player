@echo off
echo ========================================================
echo   Launching RT Media Player (Alpha Build)
echo ========================================================
echo.
dotnet run --project src\ReconMediaPlayer.App\ReconMediaPlayer.App.csproj
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo [ERROR] Build or execution failed. Ensure .NET 10 SDK is installed.
    pause
)
