@echo off
echo.
echo  ==========================================
echo   AbsorptionPai Indicator - Build Script
echo  ==========================================
echo.

:: Pfade
set PROJECT_DIR=F:\Documents\ATASIndicator\AbsorptionPai
set OUTPUT_DIR=%PROJECT_DIR%\bin\Release
set ATAS_INDICATORS=C:\Users\Bernd Schweigert\AppData\Roaming\ATAS\Indicators
set DLL_NAME=AbsorptionPai.dll

:: Kompilieren
echo  [1/2] Kompiliere %DLL_NAME% ...
echo.
dotnet build "%PROJECT_DIR%\AbsorptionPai.csproj" -c Release --nologo

if %ERRORLEVEL% neq 0 (
    echo.
    echo  FEHLER beim Kompilieren!
    echo  Bitte Fehlermeldung oben pruefen.
    echo.
    pause
    exit /b 1
)

:: DLL nach ATAS kopieren
echo.
echo  [2/2] Kopiere DLL nach ATAS Indicators...
if not exist "%ATAS_INDICATORS%" mkdir "%ATAS_INDICATORS%"
copy /Y "%OUTPUT_DIR%\%DLL_NAME%" "%ATAS_INDICATORS%\%DLL_NAME%"

if %ERRORLEVEL% neq 0 (
    echo.
    echo  FEHLER beim Kopieren!
    echo  Ist ATAS noch geoeffnet und hat die DLL gesperrt?
    echo  ATAS schliessen und nochmal versuchen.
    echo.
    pause
    exit /b 1
)

echo.
echo  Fertig! %DLL_NAME% wurde nach ATAS kopiert.
echo.
echo  Naechster Schritt in ATAS:
echo  ATAS neu starten, dann AbsorptionPai aus der
echo  Indikator-Liste zum Chart hinzufuegen.
echo.
pause
