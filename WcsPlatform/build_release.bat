@echo off
REM War3ft Complete RPG Platform - Build Release Script
REM Builds and creates deployment packages for Windows and Linux

echo.
echo ===============================================
echo   War3ft Complete RPG Platform - Build Script
echo ===============================================
echo.

set PROJECT_DIR=%~dp0
set BUILD_DIR=%PROJECT_DIR%build
set RELEASE_DIR=%BUILD_DIR%\release

REM Clean previous build
if exist "%BUILD_DIR%" (
    echo Cleaning previous build...
    rmdir /s /q "%BUILD_DIR%"
)

mkdir "%BUILD_DIR%"
mkdir "%RELEASE_DIR%"

echo.
echo Building WcsEngine core library...
echo.

dotnet build "%PROJECT_DIR%WcsEngine\WcsEngine.csproj" -c Release -o "%BUILD_DIR%\temp"

if %errorlevel% neq 0 (
    echo ERROR: Failed to build WcsEngine
    pause
    exit /b 1
)

echo.
echo Building WcsCs2Adapter plugin...
echo.

dotnet build "%PROJECT_DIR%WcsCs2Adapter\WcsCs2Adapter.csproj" -c Release

if %errorlevel% neq 0 (
    echo ERROR: Failed to build WcsCs2Adapter
    pause
    exit /b 1
)

echo.
echo Publishing for Linux x64...
echo.

dotnet publish "%PROJECT_DIR%WcsCs2Adapter\WcsCs2Adapter.csproj" -c Release -r linux-x64 --self-contained false -o "%RELEASE_DIR%\runtime-linux"

if %errorlevel% neq 0 (
    echo ERROR: Failed to publish for Linux
    pause
    exit /b 1
)

echo.
echo Publishing for Windows x64...
echo.

dotnet publish "%PROJECT_DIR%WcsCs2Adapter\WcsCs2Adapter.csproj" -c Release -r win-x64 --self-contained false -o "%RELEASE_DIR%\runtime-windows"

if %errorlevel% neq 0 (
    echo ERROR: Failed to publish for Windows
    pause
    exit /b 1
)

echo.
echo Creating deployment package...
echo.

REM Copy additional configuration files
copy "%PROJECT_DIR%WcsCs2Adapter\bin\Release\net8.0\balance.json" "%RELEASE_DIR%\runtime-linux\" >nul 2>&1
copy "%PROJECT_DIR%WcsCs2Adapter\bin\Release\net8.0\server_config.json" "%RELEASE_DIR%\runtime-linux\" >nul 2>&1
copy "%PROJECT_DIR%WcsCs2Adapter\bin\Release\net8.0\live_ops.json" "%RELEASE_DIR%\runtime-linux\" >nul 2>&1

copy "%PROJECT_DIR%WcsCs2Adapter\bin\Release\net8.0\balance.json" "%RELEASE_DIR%\runtime-windows\" >nul 2>&1
copy "%PROJECT_DIR%WcsCs2Adapter\bin\Release\net8.0\server_config.json" "%RELEASE_DIR%\runtime-windows\" >nul 2>&1
copy "%PROJECT_DIR%WcsCs2Adapter\bin\Release\net8.0\live_ops.json" "%RELEASE_DIR%\runtime-windows\" >nul 2>&1

REM Copy content directory
if exist "%PROJECT_DIR%WcsCs2Adapter\bin\Release\net8.0\content" (
    xcopy "%PROJECT_DIR%WcsCs2Adapter\bin\Release\net8.0\content" "%RELEASE_DIR%\runtime-linux\content\" /E /I /H /Y >nul 2>&1
    xcopy "%PROJECT_DIR%WcsCs2Adapter\bin\Release\net8.0\content" "%RELEASE_DIR%\runtime-windows\content\" /E /I /H /Y >nul 2>&1
)

echo.
echo Creating archive files...
echo.

REM Create Linux archive
powershell "Compress-Archive -Path '%RELEASE_DIR%\runtime-linux\*' -DestinationPath '%BUILD_DIR%\war3ft-platform-linux.zip' -Force"

REM Create Windows archive
powershell "Compress-Archive -Path '%RELEASE_DIR%\runtime-windows\*' -DestinationPath '%BUILD_DIR%\war3ft-platform-windows.zip' -Force"

echo.
echo ===============================================
echo         BUILD COMPLETED SUCCESSFULLY!
echo ===============================================
echo.
echo Build artifacts created:
echo.
echo   📦 %BUILD_DIR%\war3ft-platform-linux.zip
echo      - Ready for Linux CS2 servers
echo.
echo   📦 %BUILD_DIR%\war3ft-platform-windows.zip
echo      - Ready for Windows CS2 servers
echo.
echo Deployment instructions:
echo.
echo   Linux: Extract war3ft-platform-linux.zip contents to:
echo          cs2/addons/counterstrikesharp/plugins/
echo.
echo   Windows: Extract war3ft-platform-windows.zip contents to:
echo            cs2/addons/counterstrikesharp/plugins/
echo.
echo   Then restart your CS2 server!
echo.
echo ===============================================
echo.

pause
