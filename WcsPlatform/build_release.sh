#!/bin/bash

# War3ft Complete RPG Platform - Build Release Script (Linux)
# Builds and creates deployment packages for Linux and Windows

set -e  # Exit on any error

echo ""
echo "==============================================="
echo "  War3ft Complete RPG Platform - Build Script"
echo "==============================================="
echo ""

PROJECT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BUILD_DIR="$PROJECT_DIR/build"
RELEASE_DIR="$BUILD_DIR/release"

# Colors for output
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
BLUE='\033[0;34m'
NC='\033[0m' # No Color

print_step() {
    echo -e "${BLUE}[STEP]${NC} $1"
}

print_success() {
    echo -e "${GREEN}[SUCCESS]${NC} $1"
}

print_error() {
    echo -e "${RED}[ERROR]${NC} $1"
}

print_warning() {
    echo -e "${YELLOW}[WARNING]${NC} $1"
}

# Check if dotnet is installed
if ! command -v dotnet &> /dev/null; then
    print_error "dotnet CLI is not installed or not in PATH"
    print_error "Please install .NET 8.0 SDK from: https://dotnet.microsoft.com/download"
    exit 1
fi

print_step "Checking dotnet version..."
dotnet --version

# Clean previous build
if [ -d "$BUILD_DIR" ]; then
    print_step "Cleaning previous build..."
    rm -rf "$BUILD_DIR"
fi

mkdir -p "$BUILD_DIR"
mkdir -p "$RELEASE_DIR"

print_step "Building WcsEngine core library..."

if ! dotnet build "$PROJECT_DIR/WcsEngine/WcsEngine.csproj" -c Release -o "$BUILD_DIR/temp"; then
    print_error "Failed to build WcsEngine"
    exit 1
fi

print_step "Building WcsCs2Adapter plugin..."

if ! dotnet build "$PROJECT_DIR/WcsCs2Adapter/WcsCs2Adapter.csproj" -c Release; then
    print_error "Failed to build WcsCs2Adapter"
    exit 1
fi

print_step "Publishing for Linux x64..."

if ! dotnet publish "$PROJECT_DIR/WcsCs2Adapter/WcsCs2Adapter.csproj" \
    -c Release \
    -r linux-x64 \
    --self-contained false \
    -o "$RELEASE_DIR/runtime-linux"; then
    print_error "Failed to publish for Linux"
    exit 1
fi

print_step "Publishing for Windows x64..."

if ! dotnet publish "$PROJECT_DIR/WcsCs2Adapter/WcsCs2Adapter.csproj" \
    -c Release \
    -r win-x64 \
    --self-contained false \
    -o "$RELEASE_DIR/runtime-windows"; then
    print_warning "Failed to publish for Windows (this may be expected on Linux build machine)"
    print_warning "Windows runtime package may not be available"
fi

print_step "Setting up deployment packages..."

# Copy configuration files to both runtime packages
for runtime in linux windows; do
    if [ -d "$RELEASE_DIR/runtime-$runtime" ]; then
        cp -f "$PROJECT_DIR/WcsCs2Adapter/bin/Release/net8.0/balance.json" "$RELEASE_DIR/runtime-$runtime/" 2>/dev/null || true
        cp -f "$PROJECT_DIR/WcsCs2Adapter/bin/Release/net8.0/server_config.json" "$RELEASE_DIR/runtime-$runtime/" 2>/dev/null || true
        cp -f "$PROJECT_DIR/WcsCs2Adapter/bin/Release/net8.0/live_ops.json" "$RELEASE_DIR/runtime-$runtime/" 2>/dev/null || true

        # Copy content directory if it exists
        if [ -d "$PROJECT_DIR/WcsCs2Adapter/bin/Release/net8.0/content" ]; then
            cp -r "$PROJECT_DIR/WcsCs2Adapter/bin/Release/net8.0/content" "$RELEASE_DIR/runtime-$runtime/" 2>/dev/null || true
        fi
    fi
done

print_step "Creating archive files..."

# Create Linux archive
if [ -d "$RELEASE_DIR/runtime-linux" ]; then
    cd "$RELEASE_DIR"
    tar -czf "war3ft-platform-linux.tar.gz" -C runtime-linux .
    cd "$PROJECT_DIR"
    print_success "Created: $BUILD_DIR/release/war3ft-platform-linux.tar.gz"
fi

# Create Windows archive (if available)
if [ -d "$RELEASE_DIR/runtime-windows" ]; then
    cd "$RELEASE_DIR"
    zip -r "war3ft-platform-windows.zip" runtime-windows/ >/dev/null 2>&1 || {
        tar -czf "war3ft-platform-windows.tar.gz" -C runtime-windows .
    }
    cd "$PROJECT_DIR"
    if [ -f "$RELEASE_DIR/war3ft-platform-windows.zip" ]; then
        print_success "Created: $BUILD_DIR/release/war3ft-platform-windows.zip"
    else
        print_success "Created: $BUILD_DIR/release/war3ft-platform-windows.tar.gz"
    fi
fi

# Create version info file
cat > "$BUILD_DIR/release/version.txt" << EOF
War3ft Complete RPG Platform v2.0.0
Built on: $(date)
Build machine: $(uname -s) $(uname -m)
.NET version: $(dotnet --version)

This package contains:
- WcsCs2Adapter.dll (main plugin)
- WcsEngine.dll (core engine)
- Configuration files (balance.json, server_config.json, live_ops.json)
- Content directory with races and skills
- Deployment scripts for Linux and Windows
- Complete documentation

Deployment:
1. Extract archive to a temporary directory
2. Run deploy_linux.sh (Linux) or deploy_windows.bat (Windows)
3. Or manually copy files to cs2/addons/counterstrikesharp/plugins/
4. Restart CS2 server

For more information, see README_DEPLOYMENT.md
EOF

print_success "Build completed successfully!"
echo ""
echo "==============================================="
echo "         BUILD COMPLETED SUCCESSFULLY!"
echo "==============================================="
echo ""
echo "Build artifacts created in: $BUILD_DIR/release/"
echo ""

if [ -f "$BUILD_DIR/release/war3ft-platform-linux.tar.gz" ]; then
echo "📦 war3ft-platform-linux.tar.gz"
echo "   - Ready for Linux CS2 servers"
echo ""
fi

if [ -f "$BUILD_DIR/release/war3ft-platform-windows.zip" ] || [ -f "$BUILD_DIR/release/war3ft-platform-windows.tar.gz" ]; then
echo "📦 war3ft-platform-windows.zip/tar.gz"
echo "   - Ready for Windows CS2 servers"
echo ""
fi

echo "🚀 Deployment Instructions:"
echo ""
echo "Linux Server:"
echo "  tar -xzf war3ft-platform-linux.tar.gz"
echo "  cd war3ft-platform-linux"
echo "  chmod +x deploy_linux.sh"
echo "  ./deploy_linux.sh"
echo ""
echo "Windows Server:"
echo "  Extract war3ft-platform-windows.zip"
echo "  cd war3ft-platform-windows"
echo "  deploy_windows.bat"
echo ""
echo "Then restart your CS2 server!"
echo ""
echo "==============================================="
echo ""

print_step "Build script completed. Happy deploying! 🎉"
