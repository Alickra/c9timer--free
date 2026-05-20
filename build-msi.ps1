$ErrorActionPreference = "Stop"
$platforms = @("win-x64", "win-x86", "win-arm64")
$version = "1.0.0.0"

foreach ($rid in $platforms) {
    Write-Host "========================================" -ForegroundColor Cyan
    Write-Host "Building MSI for $rid" -ForegroundColor Cyan
    Write-Host "========================================" -ForegroundColor Cyan

    # 1. Publish
    Write-Host "Publishing C9Timer ($rid)..."
    dotnet publish C9Timer/C9Timer.csproj -c Release -r $rid --self-contained true -o "publish/$rid"
    if ($LASTEXITCODE -ne 0) { throw "Publish failed for $rid" }

    # 2. Build MSI
    Write-Host "Building MSI ($rid)..."
    dotnet build C9Timer.Installer/C9Timer.Installer.wixproj -c Release `
        -p:PublishDir="$PSScriptRoot\publish\$rid" `
        -p:OutputName="C9Timer-$rid" `
        -o "msi/$rid"
    if ($LASTEXITCODE -ne 0) { throw "MSI build failed for $rid" }

    Write-Host "Done: msi/$rid/" -ForegroundColor Green
    Write-Host ""
}

Write-Host "All MSI packages built successfully!" -ForegroundColor Green
