$ErrorActionPreference = "Stop"

# ============================================
# C9Timer EXE 安装包构建脚本
# 依赖: Inno Setup 6 (ISCC.exe)
# ============================================

$version = "1.1.6"
$platforms = @(
    @{ Rid = "win-x64";   Arch = "x64" },
    @{ Rid = "win-x86";   Arch = "x86" },
    @{ Rid = "win-arm64"; Arch = "arm64" }
)

# 查找 ISCC.exe
$isccPaths = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe"
)

$iscc = $null
foreach ($p in $isccPaths) {
    if (Test-Path $p) {
        $iscc = $p
        break
    }
}

# 也检查 PATH 中是否有 ISCC
if (-not $iscc) {
    $iscc = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source
}

if (-not $iscc) {
    Write-Host "ERROR: 找不到 Inno Setup 6 (ISCC.exe)" -ForegroundColor Red
    Write-Host "请从 https://jrsoftware.org/isdl.php 下载安装 Inno Setup 6" -ForegroundColor Yellow
    exit 1
}

Write-Host "使用 ISCC: $iscc" -ForegroundColor Cyan
Write-Host ""

foreach ($platform in $platforms) {
    $rid = $platform.Rid
    $arch = $platform.Arch

    Write-Host "========================================" -ForegroundColor Cyan
    Write-Host "构建 $rid EXE 安装包" -ForegroundColor Cyan
    Write-Host "========================================" -ForegroundColor Cyan

    # 1. dotnet publish
    Write-Host "正在发布 C9Timer ($rid)..."
    dotnet publish C9Timer/C9Timer.csproj -c Release -r $rid --self-contained true -o "publish/$rid"
    if ($LASTEXITCODE -ne 0) { throw "发布失败: $rid" }

    # 2. Inno Setup 编译
    Write-Host "正在生成 EXE 安装包 ($rid)..."
    $publishDir = (Resolve-Path "publish/$rid").Path
    & $iscc "/DPublishDir=$publishDir" "/DAppArch=$arch" "/DAppVersion=$version" "installer/C9Timer.iss"
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup 编译失败: $rid" }

    Write-Host "完成: output/$arch/" -ForegroundColor Green
    Write-Host ""
}

Write-Host "所有 EXE 安装包构建完成!" -ForegroundColor Green
Write-Host "输出目录: output/" -ForegroundColor Green
