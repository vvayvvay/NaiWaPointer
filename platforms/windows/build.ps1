# 在任意目录运行此脚本即可重新生成单文件程序。构建不会启动桌面光标。
[CmdletBinding()]
param([switch]$StageUpgrade)

$ErrorActionPreference = 'Stop'
$framework = if ([Environment]::Is64BitOperatingSystem) { 'Framework64' } else { 'Framework' }
$compiler = Join-Path $env:WINDIR "Microsoft.NET\$framework\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw '未找到 Windows 自带的 C# 编译器。请确认已安装 .NET Framework 4.8。'
}

$common = @('/nologo', '/langversion:5', '/codepage:65001', '/optimize+', '/platform:anycpu',
            '/resource:..\..\shared\poses.bin,poses.bin',
            '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll')
$iconInputs = @('src\Motion.cs', 'src\Art.cs', 'src\PoseLibrary.cs', 'tools\IconMaker.cs')
$resources = @('/resource:build\pointer.ico,pointer.ico', '/win32icon:build\pointer.ico',
               '/resource:..\..\LICENSE.md,LICENSE.md', '/resource:..\..\NOTICE.md,NOTICE.md',
               '/win32manifest:src\app.manifest')
$audioDir = Join-Path $PSScriptRoot '..\..\shared\audio'
if ($env:NAIWAPOINTER_AUDIO_DIR) {
    $audioDir = (Resolve-Path -LiteralPath $env:NAIWAPOINTER_AUDIO_DIR).ProviderPath
} else {
    $expected = (Get-Content -LiteralPath (Join-Path $audioDir 'laugh.sha256') -Raw).Split(' ')[0]
    if ((Get-FileHash -LiteralPath (Join-Path $audioDir 'laugh-full.wav') -Algorithm SHA256).Hash -ne $expected) {
        throw 'laugh-full.wav 与 4 秒原版笑声不符。'
    }
}
$files = [ordered]@{
    'laugh-full.wav' = 'laugh.wav'
    'LICENCE' = 'laugh-license.txt'
    'laugh-source.txt' = 'laugh-source.txt'
}
foreach ($name in $files.Keys) {
    $item = Get-Item -LiteralPath (Join-Path $audioDir $name)
    if ($item.PSIsContainer -or !$item.Length) { throw "音频包文件无效：$name" }
    $resources += "/resource:$($item.FullName),$($files[$name])"
}

# Use a separate staging directory so the previous working build survives compiler errors.
$output = [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'build')).FullName
$stage = Join-Path $output ('.stage-' + [guid]::NewGuid().ToString('N'))
$maker = Join-Path $stage 'IconMaker.exe'
$stagedExe = Join-Path $stage 'NaiWaPointer-Windows.exe'
$target = Join-Path $output 'NaiWaPointer-Windows.exe'
if ($StageUpgrade) { $target = Join-Path $output 'NaiWaPointer-Windows.pending.exe' }

Push-Location -LiteralPath $PSScriptRoot
try {
    $null = New-Item -ItemType Directory -Path $stage
    Write-Host '正在绘制奶蛙图标…'
    & $compiler @common /target:exe "/out:$maker" @iconInputs
    if ($LASTEXITCODE -ne 0) { throw '图标工具编译失败。' }
    & $maker 'build\pointer.ico'
    if ($LASTEXITCODE -ne 0) { throw '图标生成失败。' }

    Write-Host '正在编译奶蛙跟班…'
    [string[]]$sources = Get-ChildItem -LiteralPath 'src' -Filter '*.cs' -File |
        Sort-Object Name | ForEach-Object { $_.FullName }
    & $compiler @common /target:winexe "/out:$stagedExe" @resources @sources
    if ($LASTEXITCODE -ne 0) { throw '主程序编译失败。' }

    try {
        if (Test-Path -LiteralPath $target -PathType Leaf) {
            [IO.File]::Replace($stagedExe, $target, [NullString]::Value)
        } else {
            [IO.File]::Move($stagedExe, $target)
        }
    }
    catch {
        throw "无法更新 $target。若奶蛙跟班正在运行，请先从托盘退出再构建。$($_.Exception.Message)"
    }
    Write-Host "已生成 $target"
}
finally {
    Pop-Location
    # Only this invocation's two intermediate binaries are disposable.
    foreach ($file in @($maker, $stagedExe)) {
        if (Test-Path -LiteralPath $file -PathType Leaf) { Remove-Item -LiteralPath $file -Force }
    }
    if (Test-Path -LiteralPath $stage -PathType Container) { [IO.Directory]::Delete($stage, $false) }
}
