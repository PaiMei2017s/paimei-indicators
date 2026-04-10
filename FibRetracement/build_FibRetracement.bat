@echo off
echo.
echo  ==========================================
echo   FibRetracement Indicator - Build Script
echo  ==========================================
echo.

set PROJECT_DIR=F:\Documents\ATASIndicator\FibRetracement
set OUTPUT_DIR=%PROJECT_DIR%\bin\Release
set ATAS_INDICATORS=C:\Users\Bernd Schweigert\AppData\Roaming\ATAS\Indicators
set DLL_NAME=FibRetracement.dll

echo  [1/2] Kompiliere %DLL_NAME% ...
echo.
dotnet build "%PROJECT_DIR%\FibRetracement.csproj" -c Release --nologo

if %ERRORLEVEL% neq 0 (
    echo.
    echo  FEHLER beim Kompilieren!
    pause
    exit /b 1
)

echo.
echo  [2/2] Kopiere DLL nach ATAS Indicators...
if not exist "%ATAS_INDICATORS%" mkdir "%ATAS_INDICATORS%"
copy /Y "%OUTPUT_DIR%\%DLL_NAME%" "%ATAS_INDICATORS%\%DLL_NAME%"

if %ERRORLEVEL% neq 0 (
    echo.
    echo  FEHLER beim Kopieren! ATAS geschlossen?
    pause
    exit /b 1
)

echo.
echo  Fertig! %DLL_NAME% wurde nach ATAS kopiert.
echo.
pause
