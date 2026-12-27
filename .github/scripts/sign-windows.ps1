# For an isolated Windows runner with an exportable code-signing certificate.
$ErrorActionPreference = 'Stop'
if (!$env:WINDOWS_PFX_BASE64 -or !$env:WINDOWS_PFX_PASSWORD) {
    throw 'Set WINDOWS_PFX_BASE64 and WINDOWS_PFX_PASSWORD before enabling signing.'
}
$executable = Join-Path $PSScriptRoot '..\..\platforms\windows\build\NaiWaPointer-Windows.exe'
$sdk = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
$tool = Get-ChildItem -Path "$sdk\10.*\x64\signtool.exe" -File |
    Sort-Object { [version]$_.Directory.Parent.Name } -Descending | Select-Object -First 1
if (!$tool) { throw 'Windows SDK SignTool is missing.' }

$pfx = Join-Path $env:RUNNER_TEMP ([guid]::NewGuid().ToString('N') + '.pfx')
try {
    [IO.File]::WriteAllBytes($pfx, [Convert]::FromBase64String($env:WINDOWS_PFX_BASE64))
    & $tool.FullName sign /fd SHA256 /tr http://timestamp.digicert.com /td SHA256 /f $pfx /p $env:WINDOWS_PFX_PASSWORD $executable
    if ($LASTEXITCODE -ne 0) { throw 'Signing failed.' }
    & $tool.FullName verify /pa /all $executable
    if ($LASTEXITCODE -ne 0) { throw 'Authenticode verification failed.' }
} finally {
    if (Test-Path -LiteralPath $pfx) { Remove-Item -LiteralPath $pfx -Force }
}
