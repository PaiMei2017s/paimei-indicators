@echo off
echo.
echo  PaiMei AutoTrader - Build Script
echo  ----------------------------------

set PROJECT_DIR=F:\Documents\ATASIndicator\PaiMeiAutotrader
set OUTPUT_DIR=%PROJECT_DIR%\bin\Release
set ATAS_STRATEGIES=C:\Users\Bernd Schweigert\AppData\Roaming\ATAS\Strategies

echo  Kompiliere...
dotnet build "%PROJECT_DIR%\PaiMeiAutoTrader.csproj" -c Release

if %ERRORLEVEL% neq 0 (
    echo.
    echo  FEHLER beim Kompilieren!
    pause
    exit /b 1
)

echo.
echo  Kopiere DLL nach ATAS Strategies...
if not exist "%ATAS_STRATEGIES%" mkdir "%ATAS_STRATEGIES%"
copy /Y "%OUTPUT_DIR%\PaiMeiAutoTrader.dll" "%ATAS_STRATEGIES%\PaiMeiAutoTrader.dll"

echo.
echo  Fertig! DLL wurde nach ATAS kopiert.
echo  Bitte in ATAS auf den blinkenden Button klicken um die Strategy zu laden.
echo.
pause
