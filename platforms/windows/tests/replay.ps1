# Replay synthetic motion only. No system pointer events are sent.
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$framework = if ([Environment]::Is64BitOperatingSystem) { 'Framework64' } else { 'Framework' }
$compiler = Join-Path $env:WINDIR "Microsoft.NET\$framework\v4.0.30319\csc.exe"
$program = Join-Path ([IO.Path]::GetTempPath()) ('NaiWaPointerReplay-' + [guid]::NewGuid().ToString('N') + '.exe')
$poses = Join-Path $project '..\..\shared\poses.bin'
$sources = @(
    (Join-Path $project 'src\Motion.cs')
    (Join-Path $project 'src\PoseLibrary.cs')
    (Join-Path $PSScriptRoot 'DirectionReplay.cs')
)

try {
    & $compiler /nologo /langversion:5 /codepage:65001 /optimize+ /r:System.Drawing.dll /target:exe "/out:$program" "/resource:$poses,poses.bin" @sources
    if ($LASTEXITCODE -ne 0) { throw 'Replay compilation failed.' }
    & $program
    if ($LASTEXITCODE -ne 0) { throw 'Replay failed.' }
}
finally {
    if (Test-Path -LiteralPath $program) { Remove-Item -LiteralPath $program }
}
