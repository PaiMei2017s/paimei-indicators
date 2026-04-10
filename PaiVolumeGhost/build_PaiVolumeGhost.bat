@echo off
set PROJECT_DIR=F:\Documents\ATASIndicator\PaiVolumeGhost
set OUTPUT_DIR=%PROJECT_DIR%\bin\Release\net10.0-windows
set ATAS_INDICATORS=C:\Users\Bernd Schweigert\AppData\Roaming\ATAS\Indicators
set DLL_NAME=PaiVolumeGhost.dll

echo [1/2] Kompiliere %DLL_NAME% ...
dotnet build "%PROJECT_DIR%\PaiVolumeGhost.csproj" -c Release --nologo

if %ERRORLEVEL% neq 0 (
    echo FEHLER beim Kompilieren!
    pause
    exit /b 1
)

echo [2/2] Kopiere DLL nach ATAS Indicators...
if not exist "%ATAS_INDICATORS%" mkdir "%ATAS_INDICATORS%"
copy /Y "%OUTPUT_DIR%\%DLL_NAME%" "%ATAS_INDICATORS%\%DLL_NAME%"

if %ERRORLEVEL% neq 0 (
    echo FEHLER beim Kopieren! ATAS geschlossen?
    pause
    exit /b 1
)

echo Fertig! %DLL_NAME% wurde nach ATAS kopiert.
pause
