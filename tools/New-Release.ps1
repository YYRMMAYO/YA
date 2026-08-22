# 司南工具箱 发布工具链（v5.9.0 起）
# 用法: powershell -File tools\New-Release.ps1 -Version 5.9.0 [-SkipInstaller] [-SkipRelease]
#
# 步骤:
#   1. dotnet publish (Release / win-x64 / SelfContained + ReadyToRun)
#   2. 生成 manifest-v{版本}.json（发布目录全部文件的 SHA-256 清单，增量更新基线）
#   3. 打包绿色版 zip
#   4. 差量包 patch-v{上一版}_to-v{版本}.zip：
#      优先从 GitHub Releases 下载上一版清单；无清单时从 git 标签重建上一版并生成
#   5. Inno Setup 安装包（可选）+ SHA-256
#   6. gh release create 上传全部资产，Release body 声明安装包 SHA-256
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [switch]$SkipInstaller,
    [switch]$SkipRelease
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
Set-Location $RepoRoot

function Get-Sha256([string]$Path) {
    (Get-FileHash -Path $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

# ===== 1. publish =====
Write-Host "== [1/6] dotnet publish v$Version ==" -ForegroundColor Cyan
dotnet publish WINHELP.csproj -c Release -r win-x64 --nologo -v q
if ($LASTEXITCODE -ne 0) { throw "publish failed" }
$PublishDir = Join-Path $RepoRoot "bin\Release\net10.0-windows\win-x64\publish"
if (-not (Test-Path (Join-Path $PublishDir "司南工具箱.exe"))) { throw "publish output missing" }

$DistDir = Join-Path $RepoRoot "dist"
New-Item -ItemType Directory -Force -Path $DistDir | Out-Null

# ===== 2. manifest =====
Write-Host "== [2/6] 生成文件清单 ==" -ForegroundColor Cyan
$files = @()
Get-ChildItem -Recurse -File $PublishDir | ForEach-Object {
    $rel = $_.FullName.Substring($PublishDir.Length + 1).Replace('\', '/')
    $files += @{
        path   = $rel
        sha256 = Get-Sha256 $_.FullName
        size   = $_.Length
    }
}
$manifest = [ordered]@{
    version     = $Version
    generatedAt = (Get-Date).ToUniversalTime().ToString("o")
    files       = $files
}
$ManifestPath = Join-Path $DistDir "manifest-v$Version.json"
$manifest | ConvertTo-Json -Depth 5 | Set-Content -Path $ManifestPath -Encoding UTF8
Write-Host ("   清单文件数: {0}" -f $files.Count)

# ===== 3. 绿色版 zip =====
Write-Host "== [3/6] 打包绿色版 ==" -ForegroundColor Cyan
$FullZip = Join-Path $DistDir "SinanToolbox_v${Version}_full.zip"
if (Test-Path $FullZip) { Remove-Item $FullZip -Force }
Compress-Archive -Path (Join-Path $PublishDir '*') -DestinationPath $FullZip

# ===== 4. 差量包 =====
Write-Host "== [4/6] 生成差量包 ==" -ForegroundColor Cyan
$PatchZip = $null
# 找上一版 tag（按版本号排序取小于当前的最高者）
$tags = git tag --list | Where-Object { $_ -match '^[vV]\d+(\.\d+)*$' } | ForEach-Object {
    $verStr = ($_ -replace '^[vV]', '')
    try { [pscustomobject]@{ Tag = $_; Ver = [version]$verStr } } catch { $null }
} | Where-Object { $_ -ne $null } | Sort-Object Ver -Descending
$curVer = [version]$Version
$prev = $tags | Where-Object { $_.Ver -lt $curVer } | Select-Object -First 1

if ($prev) {
    $PrevManifestPath = Join-Path $DistDir "manifest-v$($prev.Ver).json"
    # 先尝试从 GitHub Releases 下载上一版清单
    $downloaded = $false
    if (-not (Test-Path $PrevManifestPath)) {
        try {
            $null = gh release download "$($prev.Tag)" --pattern "manifest-v$($prev.Ver).json" --output $PrevManifestPath 2>&1
            if ($LASTEXITCODE -eq 0 -and (Test-Path $PrevManifestPath)) { $downloaded = $true }
        } catch { $downloaded = $false }
    } else { $downloaded = $true }

    # 无清单 → 从 git 标签重建上一版
    if (-not $downloaded) {
        Write-Host "   上一版 $($prev.Tag) 无清单，从源码重建…"
        $Worktree = Join-Path $env:TEMP "winhelp_rel_$($prev.Ver)"
        if (Test-Path $Worktree) { git worktree remove $Worktree --force 2>$null | Out-Null }
        git worktree add $Worktree $prev.Tag | Out-Null
        Push-Location $Worktree
        dotnet publish WINHELP.csproj -c Release -r win-x64 --nologo -v q
        if ($LASTEXITCODE -ne 0) { Pop-Location; throw "prev publish failed" }
        Pop-Location
        $PrevPublish = Join-Path $Worktree "bin\Release\net10.0-windows\win-x64\publish"
        $pfiles = @()
        Get-ChildItem -Recurse -File $PrevPublish | ForEach-Object {
            $pfiles += @{ path = $_.FullName.Substring($PrevPublish.Length + 1).Replace('\', '/'); sha256 = Get-Sha256 $_.FullName }
        }
        [ordered]@{ version = "$($prev.Ver)"; files = $pfiles } |
            ConvertTo-Json -Depth 5 | Set-Content -Path $PrevManifestPath -Encoding UTF8
        git worktree remove $Worktree --force | Out-Null
    }

    # 对比清单生成差量 zip（仅变更/新增文件）
    $prevJson = Get-Content $PrevManifestPath -Raw | ConvertFrom-Json
    $prevMap = @{}
    foreach ($f in $prevJson.files) { $prevMap[$f.path] = $f.sha256.ToLowerInvariant() }
    $changed = @()
    foreach ($f in $files) {
        if (-not $prevMap.ContainsKey($f.path) -or $prevMap[$f.path] -ne $f.sha256) { $changed += $f.path }
    }
    Write-Host ("   变更文件: {0}/{1}" -f $changed.Count, $files.Count)
    if ($changed.Count -gt 0 -and $changed.Count -lt $files.Count) {
        $PatchZip = Join-Path $DistDir "patch-v$($prev.Ver)_to-v$Version.zip"
        if (Test-Path $PatchZip) { Remove-Item $PatchZip -Force }
        $tmpStage = Join-Path $env:TEMP "winhelp_patch_stage"
        if (Test-Path $tmpStage) { Remove-Item $tmpStage -Recurse -Force }
        New-Item -ItemType Directory -Path $tmpStage | Out-Null
        foreach ($rel in $changed) {
            $src = Join-Path $PublishDir ($rel.Replace('/', '\'))
            $dst = Join-Path $tmpStage ($rel.Replace('/', '\'))
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $dst) | Out-Null
            Copy-Item $src $dst
        }
        Compress-Archive -Path (Join-Path $tmpStage '*') -DestinationPath $PatchZip
        Remove-Item $tmpStage -Recurse -Force
    }
}

# ===== 5. 安装包（Inno Setup） =====
Write-Host "== [5/6] 安装包 ==" -ForegroundColor Cyan
$InstallerPath = $null
if (-not $SkipInstaller) {
    $Issc = "C:\Program Files (x86)\Inno Setup 6\ISCC.exe"
    if (Test-Path $Issc) {
        & $Issc /DAppVersion=$Version (Join-Path $RepoRoot "WINHELP_Installer.iss") | Out-Null
        if ($LASTEXITCODE -ne 0) { throw "ISCC failed" }
        # iss 的 OutputDir 为 dist/，产物名 SinanToolbox_Setup_v{版本}.exe（纯 ASCII，
        # GitHub Release 资产名会剥离 CJK 字符，故安装包/压缩包一律用英文命名）
        $InstallerPath = Get-ChildItem $DistDir -Filter "SinanToolbox_Setup_v$Version.exe" |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if ($InstallerPath) { $InstallerPath = $InstallerPath.FullName }
    } else {
        Write-Host "   未找到 ISCC，跳过安装包" -ForegroundColor Yellow
    }
}

# ===== 6. GitHub Release =====
Write-Host "== [6/6] GitHub Release ==" -ForegroundColor Cyan
if (-not $SkipRelease) {
    $assets = @($ManifestPath, $FullZip)
    if ($PatchZip -and (Test-Path $PatchZip)) { $assets += $PatchZip }
    $installerShaLine = ""
    if ($InstallerPath -and (Test-Path $InstallerPath)) {
        $assets += $InstallerPath
        $sha = Get-Sha256 $InstallerPath
        $installerShaLine = "`nSHA-256: $sha`n"
    }
    $body = @"
司南工具箱 v$Version

## 更新内容
- 修复全局按钮点击无响应（v5.9.1 点击动画在预览抬起阶段提前释放鼠标捕获所致）
- 新增「WiFi 密码」模块：列出本机已保存的无线网，查看 / 复制明文密码（netsh 只读查询，显示前双重确认）
- 模块精简：移除「陪伴运行」小窗与「网站与官网」页（与 WIN 助手重复），聚焦新手修电脑核心场景

## 校验
$installerShaLine
- 文件清单: ``manifest-v$Version.json``（增量更新基线）
- 绿色版: ``SinanToolbox_v${Version}_full.zip``
$(if ($PatchZip) { "- 增量补丁: ``$(Split-Path -Leaf $PatchZip)``" })
"@
    gh release create "v$Version" @assets --title "v$Version" --notes $body
    if ($LASTEXITCODE -ne 0) { throw "gh release create failed" }
    Write-Host "Release 已发布。" -ForegroundColor Green
} else {
    Write-Host "跳过发布。产物位于 dist/:"
    Get-ChildItem $DistDir -Filter "*$Version*" | Select-Object Name, Length
}
