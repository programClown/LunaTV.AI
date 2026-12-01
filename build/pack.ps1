#requires -Version 5.1
<#
.SYNOPSIS
    LunaTV.AI 的 Windows 打包脚本：一键产出可直接分发的发行目录（可选 Native AOT）与 zip。

.EXAMPLE
    .\build\pack.ps1                       # 默认 AOT 发布，产物在 dist\
    .\build\pack.ps1 -Mode jit             # 框架依赖（体积小，目标机需装 .NET 10 运行时）
    .\build\pack.ps1 -SkipZip              # 只出目录，不打 zip
    .\build\pack.ps1 -Mode aot -Output dist\LunaTV-nightly
#>
[CmdletBinding()]
param(
    [ValidateSet('aot', 'jit')]
    [string]$Mode = 'aot',

    [ValidateSet('win-x64', 'win-arm64')]
    [string]$Runtime = 'win-x64',

    [string]$Configuration = 'Release',

    [string]$Output,

    [switch]$Portable,

    [switch]$SkipZip
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Split-Path -Parent $PSScriptRoot
$started = Get-Date

function Step($text) {
    Write-Host ""
    Write-Host "==> $text" -ForegroundColor Cyan
}

function Fail($text) {
    Write-Host "!!  $text" -ForegroundColor Red
    exit 1
}

# ---------- 原生工具链：AOT 需要 MSVC 链接器与 Windows SDK ----------
function Enable-NativeToolchain {
    $studioRoots = @(
        'C:\Program Files\Microsoft Visual Studio',
        'C:\Program Files (x86)\Microsoft Visual Studio',
        'D:\Program Files\Microsoft Visual Studio',
        'D:\Program Files (x86)\Microsoft Visual Studio'
    )

    $msvc = $null
    foreach ($root in $studioRoots) {
        if (-not (Test-Path -LiteralPath $root)) { continue }
        # VS 的目录层级是 <root>\<版本>\<Edition>\VC\Tools\MSVC\<版本号>，
        # 直接按 VC\Tools\MSVC 的名字往下找，避免猜层级。
        $tools = Get-ChildItem -LiteralPath $root -Directory -Recurse -Depth 4 -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -eq 'MSVC' -and $_.Parent -and $_.Parent.Name -eq 'Tools' }
        $candidates = $tools | ForEach-Object { Get-ChildItem -LiteralPath $_.FullName -Directory -ErrorAction SilentlyContinue }
        if ($candidates) {
            # 有桌面版 CRT 的版本优先（VS2026 只带 OneCore 组件时另作回退），同档再取最高版本。
            $msvc = $candidates |
                Sort-Object -Property @{ Expression = { Test-Path -LiteralPath (Join-Path $_.FullName 'lib\x64\libcmt.lib') }; Descending = $true }, @{ Expression = { $_.Name }; Descending = $true } |
                Select-Object -First 1
            break
        }
    }
    if (-not $msvc) { return $false }

    $bin = Join-Path $msvc.FullName 'bin\Hostx64\x64'
    if (-not (Test-Path -LiteralPath (Join-Path $bin 'link.exe'))) { return $false }

    # 桌面版 CRT 优先；只装了 UWP/OneCore 组件时退回 lib\onecore
    $libDirs = @()
    foreach ($sub in @('lib\x64', 'lib\onecore\x64')) {
        $candidate = Join-Path $msvc.FullName $sub
        if (Test-Path -LiteralPath (Join-Path $candidate 'libcmt.lib')) { $libDirs += $candidate }
    }
    if ($libDirs.Count -eq 0) { return $false }

    $sdkLib = $null
    foreach ($root in @('C:\Program Files (x86)\Windows Kits\10\Lib', 'D:\Windows Kits\10\Lib', 'C:\Program Files\Windows Kits\10\Lib', 'D:\Program Files (x86)\Windows Kits\10\Lib')) {
        if (-not (Test-Path -LiteralPath $root)) { continue }
        $ver = Get-ChildItem -LiteralPath $root -Directory -ErrorAction SilentlyContinue |
            Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'um\x64\kernel32.lib') } |
            Sort-Object -Property Name -Descending | Select-Object -First 1
        if ($ver) { $sdkLib = $ver.FullName; break }
    }
    if (-not $sdkLib) { return $false }

    $sdkVer = Split-Path -Leaf $sdkLib
    $sdkRoot = Split-Path -Parent (Split-Path -Parent $sdkLib)
    $sdkInclude = Join-Path $sdkRoot "Include\$sdkVer"

    $env:PATH = "$bin;$env:PATH"
    $lib = (@($libDirs) + @("$sdkLib\ucrt\x64", "$sdkLib\um\x64")) -join ';'
    $oldLib = $env:LIB
    $env:LIB = if ($oldLib) { "$lib;$oldLib" } else { $lib }
    $env:INCLUDE = (@(
            (Join-Path $msvc.FullName 'include'),
            (Join-Path $sdkInclude 'ucrt'),
            (Join-Path $sdkInclude 'um'),
            (Join-Path $sdkInclude 'shared')
        ) | Where-Object { Test-Path -LiteralPath $_ }) -join ';'

    $edition = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $msvc.FullName)))
    $crt = if ($libDirs[0] -like '*onecore*') { 'OneCore' } else { 'Desktop' }
    Write-Host "   $edition" -ForegroundColor DarkGray
    Write-Host "   MSVC $($msvc.Name) · SDK $sdkVer · $crt CRT" -ForegroundColor DarkGray
    return $true
}

# ---------- 版本号以 Directory.Build.props 为唯一来源 ----------
try {
    [xml]$props = Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props') -Raw -Encoding UTF8
    $node = $props.SelectSingleNode('/Project/PropertyGroup[Version]/Version')
    if (-not $node) { throw 'Directory.Build.props 里没有 Version' }
    $version = $node.InnerText.Trim()
}
catch {
    Fail "读取版本号失败：$($_.Exception.Message)"
}

$name = "LunaTV.AI-$version-$Runtime-$Mode"
if ($Portable) { $name = "$name-portable" }
$outputRoot = if ($Output) { $Output } else { Join-Path $root 'dist' }
$publishDir = if ([IO.Path]::IsPathRooted($outputRoot)) { Join-Path $outputRoot $name } else { Join-Path $root (Join-Path $outputRoot $name) }

$dotnet = (Get-Command dotnet -ErrorAction SilentlyContinue).Source
if (-not $dotnet) { Fail '找不到 dotnet，请先安装 .NET 10 SDK。' }

Write-Host "LunaTV.AI $version · $Runtime · $Mode$(if ($Portable) { ' · portable' })" -ForegroundColor Green
Write-Host "输出目录：$publishDir"

# ---------- 先关掉正在跑的程序，否则 exe / dll 会被占用 ----------
Get-Process -Name 'LunaTV.AI' -ErrorAction SilentlyContinue | ForEach-Object {
    Step "关闭运行中的 LunaTV.AI (PID $($_.Id))"
    Stop-Process -Id $_.Id -Force
    Start-Sleep -Milliseconds 500
}

Step '清理上一次的产物'
if (Test-Path -LiteralPath $publishDir) { Remove-Item -LiteralPath $publishDir -Recurse -Force }
New-Item -ItemType Directory -Path $publishDir -Force | Out-Null

# ---------- 发布 ----------
if ($Mode -eq 'aot') {
    Step '检查原生编译工具链'
    if (-not (Enable-NativeToolchain)) {
        Fail '没找到 MSVC 链接器或 Windows SDK。请在 Visual Studio 安装器里勾选「使用 C++ 的桌面开发」。'
    }
}

Step "dotnet publish（$Mode）"
$publishArgs = @(
    'publish', (Join-Path $root 'src/LunaTV.AI/LunaTV.AI.csproj'),
    '-c', $Configuration,
    '-r', $Runtime,
    '--self-contained',
    '-o', $publishDir,
    '-p:DebugType=none',
    '-p:PublishSingleFile=false'
)
if ($Mode -eq 'aot') {
    # 用 BuildAot 而不是直接 -p:PublishAot=true：后者是全局属性，会传给引用的
    # netstandard2.0 库并报 NETSDK1207。Directory.Build.props 负责折算。
    $publishArgs += '-p:BuildAot=true'
    # 本脚本自己挂好 PATH / LIB / INCLUDE，让 ILC 直接用环境里的 link.exe，
    # 不必依赖 vswhere 探测（装在非默认盘的 VS 常常探不到）。
    $publishArgs += '-p:IlcUseEnvironmentalTools=true'
}
else {
    $publishArgs += '-p:PublishAot=false'
}

$restoreArgs = @('restore', (Join-Path $root 'src/LunaTV.AI/LunaTV.AI.csproj'), '-r', $Runtime)
if ($Mode -eq 'aot') { $restoreArgs += '-p:BuildAot=true' }

& $dotnet @restoreArgs
if ($LASTEXITCODE -ne 0) { Fail "dotnet restore 失败（exit $LASTEXITCODE）。" }

& $dotnet @publishArgs
if ($LASTEXITCODE -ne 0) { Fail "dotnet publish 失败（exit $LASTEXITCODE）。AOT 需要 Visual Studio 的 C++ 桌面工具链（MSVC 链接器 + Windows SDK）。" }

# ---------- 整理产物 ----------
Step '整理产物'
$exe = Join-Path $publishDir 'LunaTV.AI.exe'
if (-not (Test-Path -LiteralPath $exe)) { Fail '没有生成 LunaTV.AI.exe。' }

Get-ChildItem -LiteralPath $publishDir -Filter '*.pdb' -File -Recurse | Remove-Item -Force
# Assets 里带的占位文件，不该出现在发行目录里
Remove-Item -LiteralPath (Join-Path $publishDir '.gitkeep') -Force -ErrorAction SilentlyContinue

# 下载器与 ffmpeg：程序会先找 exe 同目录下的 tools\win64，这里把仓库里的工具带上
$toolsSource = Join-Path $root 'src/tools/win64'
$toolsTarget = Join-Path $publishDir 'tools/win64'
if (Test-Path -LiteralPath $toolsSource) {
    New-Item -ItemType Directory -Path $toolsTarget -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $toolsSource 'N_m3u8DL-RE.exe') -Destination $toolsTarget -Force -ErrorAction SilentlyContinue
    Copy-Item -LiteralPath (Join-Path $toolsSource 'ffmpeg.exe') -Destination $toolsTarget -Force -ErrorAction SilentlyContinue
    $extra = Get-ChildItem -LiteralPath $toolsSource -File |
        Where-Object { $_.Extension -in '.dll', '.json' -and $_.Name -notlike '*Log*' }
    $extra | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $toolsTarget -Force }
}

# 说明文件
foreach ($doc in 'README.md', 'LICENSE') {
    $src = Join-Path $root $doc
    if (Test-Path -LiteralPath $src) { Copy-Item -LiteralPath $src -Destination $publishDir -Force }
}

# 便携标记：exe 旁边有这个文件，数据就落到 exe\data，整个目录拷走即可迁移
if ($Portable) {
    $marker = Join-Path $publishDir 'portable.txt'
    $lines = @(
        'LunaTV.AI 便携版',
        '',
        '数据（config.json / sources.json / luna.db）全部保存在本目录的 data\ 下，不写 %AppData%。',
        '把这个文件夹整体拷到别处（或 U 盘）就能继续用，进度与片源配置跟着走。',
        '删掉本文件即回到常规模式，数据改回 %AppData%\LunaTV.AI。'
    )
    [IO.File]::WriteAllText($marker, ($lines -join "`r`n"), (New-Object Text.UTF8Encoding $false))
    New-Item -ItemType Directory -Path (Join-Path $publishDir 'data') -Force | Out-Null
    Write-Host '便携模式：portable.txt + data\' -ForegroundColor Green
}

# mpv 运行库必须在 exe 旁边
if (-not (Test-Path -LiteralPath (Join-Path $publishDir 'libmpv-2.dll'))) {
    Write-Host '!!  没找到 libmpv-2.dll，内置播放器会起不来。' -ForegroundColor Yellow
}

# ---------- 体积与文件数 ----------
$files = Get-ChildItem -LiteralPath $publishDir -File -Recurse
$bytes = ($files | Measure-Object Length -Sum).Sum
$mb = [Math]::Round($bytes / 1MB, 1)
Write-Host ("产物：{0} 个文件，{1} MB" -f $files.Count, $mb)

# ---------- 压缩 ----------
if (-not $SkipZip) {
    Step '打包 zip'
    $zip = Join-Path (Split-Path -Parent $publishDir) "$name.zip"
    if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
    Compress-Archive -Path (Join-Path $publishDir '*') -DestinationPath $zip -CompressionLevel Optimal
    $zipMb = [Math]::Round((Get-Item -LiteralPath $zip).Length / 1MB, 1)
    Write-Host "zip：$zip（$zipMb MB）" -ForegroundColor Green
}

$elapsed = [Math]::Round(((Get-Date) - $started).TotalSeconds, 1)
Write-Host ""
Write-Host "完成，用时 $elapsed 秒。" -ForegroundColor Green
Write-Host "运行：$exe"
