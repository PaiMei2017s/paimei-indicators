@echo off
set PROJECT_DIR=F:\Documents\ATASIndicator\WickPaiPocSignal
set OUTPUT_DIR=%PROJECT_DIR%\bin\Release
set ATAS_INDICATORS=C:\Users\Bernd Schweigert\AppData\Roaming\ATAS\Indicators

echo.
echo  WickPaiPocSignal - Build Script
echo  ------------------------------------
echo  Kompiliere...
dotnet build "%PROJECT_DIR%\WickPaiPocSignal.csproj" -c Release

if %ERRORLEVEL% neq 0 (
    echo.
    echo  FEHLER beim Kompilieren!
    pause
    exit /b 1
)

echo.
echo  Kopiere DLL nach ATAS Indicators...
if not exist "%ATAS_INDICATORS%" mkdir "%ATAS_INDICATORS%"
copy /Y "%OUTPUT_DIR%\WickPaiPocSignal.dll" "%ATAS_INDICATORS%\WickPaiPocSignal.dll"

echo.
echo  Fertig! DLL nach ATAS kopiert.
echo  Bitte in ATAS Indikatoren-Liste aktualisieren.
echo.
pause
