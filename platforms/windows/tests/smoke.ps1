[CmdletBinding()]
param([switch]$Screenshots, [switch]$StageUpgrade)

$ErrorActionPreference='Stop'
$framework = if ([Environment]::Is64BitOperatingSystem) { 'Framework64' } else { 'Framework' }
$compiler = Join-Path $env:WINDIR "Microsoft.NET\$framework\v4.0.30319\csc.exe"
$project = Split-Path $PSScriptRoot -Parent
$app = Join-Path $project 'build\NaiWaPointer-Windows.exe'
if ($StageUpgrade) { $app = Join-Path $project 'build\NaiWaPointer-Windows.pending.exe' }
if (!(Test-Path -LiteralPath $app -PathType Leaf)) { throw "Run build.ps1 first. Missing $app" }
$audioDir = Join-Path $project '..\..\shared\audio'
if ($env:NAIWAPOINTER_AUDIO_DIR) { $audioDir = $env:NAIWAPOINTER_AUDIO_DIR }
$testArgs = @('--audio-dir', (Resolve-Path -LiteralPath $audioDir).ProviderPath)
if ($Screenshots) { $testArgs += '--screenshots' }

# Reference the actual packaged client without starting its entry point.
$stage = Join-Path $project ('build\.smoke-' + [guid]::NewGuid().ToString('N'))
$dest = Join-Path $stage 'NaiWaPointer.Smoke.exe'
$client = Join-Path $stage 'NaiWaPointer-Windows.exe'
Push-Location -LiteralPath $project
try {
    $null = New-Item -ItemType Directory -Path $stage
    Copy-Item -LiteralPath $app -Destination $client
    $options = @('/nologo', '/langversion:5', '/codepage:65001', '/optimize+', '/target:exe',
                 "/out:$dest", "/r:$client", '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
                 '/win32manifest:src\app.manifest')
    & $compiler @options tests\Smoke.cs
    if ($LASTEXITCODE -ne 0) { throw 'Smoke tests failed to compile.' }
    & $dest @testArgs
    if ($LASTEXITCODE -ne 0) { throw 'Smoke tests failed.' }
} finally {
    Pop-Location
    foreach ($file in @($dest, $client)) {
        if (Test-Path -LiteralPath $file -PathType Leaf) { Remove-Item -LiteralPath $file }
    }
    if (Test-Path -LiteralPath $stage -PathType Container) { [IO.Directory]::Delete($stage, $false) }
}
