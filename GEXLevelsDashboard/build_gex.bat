@echo off
set PROJECT_DIR=F:\Documents\ATASIndicator\GEXLevelsDashboard
set OUTPUT_DIR=%PROJECT_DIR%\bin\Release
set ATAS_INDICATORS=C:\Users\Bernd Schweigert\AppData\Roaming\ATAS\Indicators

echo.
echo  GEX Levels Dashboard - Build Script
echo  ------------------------------------
echo  Kompiliere...
dotnet build "%PROJECT_DIR%\GEXLevelsDashboard.csproj" -c Release

if %ERRORLEVEL% neq 0 (
    echo.
    echo  FEHLER beim Kompilieren!
    pause
    exit /b 1
)

echo.
echo  Kopiere DLL nach ATAS Indicators...
if not exist "%ATAS_INDICATORS%" mkdir "%ATAS_INDICATORS%"
copy /Y "%OUTPUT_DIR%\GEXLevelsDashboard.dll" "%ATAS_INDICATORS%\GEXLevelsDashboard.dll"

echo.
echo  Fertig! DLL nach ATAS kopiert.
echo  Bitte in ATAS Indikatoren-Liste aktualisieren.
echo.
pause
