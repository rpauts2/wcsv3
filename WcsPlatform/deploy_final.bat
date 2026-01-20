@echo off
REM War3ft Complete RPG Platform - Final Deployment Script
REM Creates runtime-linux structure matching example plugin format

echo ===============================================
echo   War3ft Complete RPG Platform
echo   Final Deployment Script
echo ===============================================
echo.

set PROJECT_DIR=%~dp0
set RELEASE_DIR=%PROJECT_DIR%WcsCs2Adapter\bin\Release\net8.0
set RUNTIME_DIR=%RELEASE_DIR%\runtime-linux
set CS2_PLUGINS_DIR=..\..\..\cs2\addons\counterstrikesharp\plugins

REM Check if build exists
if not exist "%RELEASE_DIR%\WcsCs2Adapter.dll" (
    echo ERROR: WcsCs2Adapter.dll not found. Please build the project first.
    echo Run: dotnet build -c Release
    pause
    exit /b 1
)

echo Creating runtime-linux structure...

REM Create runtime-linux directory
if exist "%RUNTIME_DIR%" rmdir /s /q "%RUNTIME_DIR%"
mkdir "%RUNTIME_DIR%"

REM Copy main plugin DLL (renamed to match example: WcsGenesis.dll)
copy "%RELEASE_DIR%\WcsCs2Adapter.dll" "%RUNTIME_DIR%\WcsGenesis.dll" >nul 2>&1
copy "%RELEASE_DIR%\WcsCs2Adapter.pdb" "%RUNTIME_DIR%\WcsGenesis.pdb" >nul 2>&1

REM Copy WcsEngine core
copy "%RELEASE_DIR%\WcsEngine.dll" "%RUNTIME_DIR%\" >nul 2>&1
copy "%RELEASE_DIR%\WcsEngine.pdb" "%RUNTIME_DIR%\" >nul 2>&1

REM Copy dependencies (matching example plugin structure)
copy "%RELEASE_DIR%\CounterStrikeSharp.API.dll" "%RUNTIME_DIR%\" >nul 2>&1
copy "%RELEASE_DIR%\Dapper.dll" "%RUNTIME_DIR%\" >nul 2>&1
copy "%RELEASE_DIR%\Microsoft.Data.Sqlite.dll" "%RUNTIME_DIR%\" >nul 2>&1
copy "%RELEASE_DIR%\Microsoft.Extensions.*.dll" "%RUNTIME_DIR%\" >nul 2>&1
copy "%RELEASE_DIR%\Newtonsoft.Json.dll" "%RUNTIME_DIR%\" >nul 2>&1
copy "%RELEASE_DIR%\Serilog.dll" "%RUNTIME_DIR%\" >nul 2>&1
copy "%RELEASE_DIR%\Serilog.Sinks.*.dll" "%RUNTIME_DIR%\" >nul 2>&1
copy "%RELEASE_DIR%\Scrutor.dll" "%RUNTIME_DIR%\" >nul 2>&1
copy "%RELEASE_DIR%\SQLitePCLRaw*.dll" "%RUNTIME_DIR%\" >nul 2>&1

REM Copy configuration files
copy "%RELEASE_DIR%\balance.json" "%RUNTIME_DIR%\" >nul 2>&1
copy "%RELEASE_DIR%\server_config.json" "%RUNTIME_DIR%\" >nul 2>&1
copy "%RELEASE_DIR%\live_ops.json" "%RUNTIME_DIR%\" >nul 2>&1

REM Copy content directory if it exists
if exist "%RELEASE_DIR%\content" (
    echo Copying content directory...
    xcopy "%RELEASE_DIR%\content" "%RUNTIME_DIR%\content\" /E /I /H /Y >nul 2>&1
)

REM Create lang directory (from example)
if not exist "%RUNTIME_DIR%\lang" mkdir "%RUNTIME_DIR%\lang"

REM Create runtimes directory structure (from example)
if not exist "%RUNTIME_DIR%\runtimes" mkdir "%RUNTIME_DIR%\runtimes"
if not exist "%RUNTIME_DIR%\runtimes\linux-x64" mkdir "%RUNTIME_DIR%\runtimes\linux-x64"
if not exist "%RUNTIME_DIR%\runtimes\win-x64" mkdir "%RUNTIME_DIR%\runtimes\win-x64"

REM Copy runtime-specific files if they exist
if exist "%RELEASE_DIR%\runtimes" (
    xcopy "%RELEASE_DIR%\runtimes\linux-x64" "%RUNTIME_DIR%\runtimes\linux-x64\" /E /I /H /Y >nul 2>&1
    xcopy "%RELEASE_DIR%\runtimes\win-x64" "%RUNTIME_DIR%\runtimes\win-x64\" /E /I /H /Y >nul 2>&1
)

REM Create deployment instructions
echo. > "%RUNTIME_DIR%\README_DEPLOYMENT.md"
echo # War3ft Complete RPG Platform - Deployment Guide >> "%RUNTIME_DIR%\README_DEPLOYMENT.md"
echo. >> "%RUNTIME_DIR%\README_DEPLOYMENT.md"
echo This runtime package contains everything needed to deploy War3ft RPG Platform to your CS2 server. >> "%RUNTIME_DIR%\README_DEPLOYMENT.md"
echo. >> "%RUNTIME_DIR%\README_DEPLOYMENT.md"
echo ## Quick Deployment: >> "%RUNTIME_DIR%\README_DEPLOYMENT.md"
echo Copy all files from this directory to: >> "%RUNTIME_DIR%\README_DEPLOYMENT.md"
echo `cs2/addons/counterstrikesharp/plugins/` >> "%RUNTIME_DIR%\README_DEPLOYMENT.md"
echo. >> "%RUNTIME_DIR%\README_DEPLOYMENT.md"
echo Then restart your CS2 server. >> "%RUNTIME_DIR%\README_DEPLOYMENT.md"

REM Create Linux deployment script
echo #!/bin/bash > "%RUNTIME_DIR%\deploy_linux.sh"
echo # War3ft Complete RPG Platform - Linux Deployment >> "%RUNTIME_DIR%\deploy_linux.sh"
echo echo "Deploying War3ft RPG Platform to CS2 server..." >> "%RUNTIME_DIR%\deploy_linux.sh"
echo cp *.dll ../cs2/addons/counterstrikesharp/plugins/ 2>/dev/null ^|^| true >> "%RUNTIME_DIR%\deploy_linux.sh"
echo cp *.json ../cs2/addons/counterstrikesharp/plugins/ 2>/dev/null ^|^| true >> "%RUNTIME_DIR%\deploy_linux.sh"
echo if [ -d "content" ]; then cp -r content ../cs2/addons/counterstrikesharp/plugins/; fi >> "%RUNTIME_DIR%\deploy_linux.sh"
echo echo "War3ft RPG Platform deployed successfully!" >> "%RUNTIME_DIR%\deploy_linux.sh"

REM Create Windows deployment script
echo @echo off > "%RUNTIME_DIR%\deploy_windows.bat"
echo REM War3ft Complete RPG Platform - Windows Deployment >> "%RUNTIME_DIR%\deploy_windows.bat"
echo echo Deploying War3ft RPG Platform to CS2 server... >> "%RUNTIME_DIR%\deploy_windows.bat"
echo copy *.dll ..\cs2\addons\counterstrikesharp\plugins\ >nul 2>&1 >> "%RUNTIME_DIR%\deploy_windows.bat"
echo copy *.json ..\cs2\addons\counterstrikesharp\plugins\ >nul 2>&1 >> "%RUNTIME_DIR%\deploy_windows.bat"
echo if exist content xcopy content ..\cs2\addons\counterstrikesharp\plugins\content\ /E /I /H /Y >nul 2>&1 >> "%RUNTIME_DIR%\deploy_windows.bat"
echo echo War3ft RPG Platform deployed successfully! >> "%RUNTIME_DIR%\deploy_windows.bat"
echo pause >> "%RUNTIME_DIR%\deploy_windows.bat"

REM Set executable permissions for Linux script
REM Note: On Windows, we can't set Linux permissions, so this is for documentation

echo.
echo ===============================================
echo         DEPLOYMENT STRUCTURE CREATED!
echo ===============================================
echo.
echo Runtime package created at:
echo   %RUNTIME_DIR%
echo.
echo Package contents:
echo   📦 WcsGenesis.dll (main plugin)
echo   📦 WcsEngine.dll (RPG core)
echo   📦 All required dependencies
echo   📦 Configuration files (balance.json, etc.)
echo   📦 Content directory with races/skills
echo   📦 Deployment scripts for Linux/Windows
echo   📦 Documentation
echo.
echo To deploy:
echo   1. Copy all files from runtime-linux/ to:
echo      cs2/addons/counterstrikesharp/plugins/
echo   2. Restart your CS2 server
echo.
echo The plugin will automatically create database and initialize.
echo.
echo ===============================================
echo.

pause
