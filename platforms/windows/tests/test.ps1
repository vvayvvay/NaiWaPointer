# Run from any directory. Compile and run tests in an isolated temporary folder.
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$framework = if ([Environment]::Is64BitOperatingSystem) { 'Framework64' } else { 'Framework' }
$compiler = Join-Path $env:WINDIR "Microsoft.NET\$framework\v4.0.30319\csc.exe"
if (!(Test-Path -LiteralPath $compiler -PathType Leaf)) { throw "Missing C# compiler at $compiler" }
$tempRoot = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).ProviderPath
$label = 'NaiWaPointerTests-' + [guid]::NewGuid().ToString('N')
$stage = Join-Path $tempRoot $label
$marker = Join-Path $stage 'disposable-test-dir'
$null = New-Item -ItemType Directory -Path $stage
Set-Content -LiteralPath $marker -Value $label -Encoding Ascii -NoNewline

function Invoke-CursorTest {
    param([string]$Suite, [string[]]$Modules, [string[]]$Resources = @())
    $program = Join-Path $stage ($Suite + 'Test.exe')
    [string[]]$sourcePaths = foreach ($module in $Modules) { Join-Path $project "src\$module.cs" }
    $testPath = Join-Path $PSScriptRoot ($Suite + 'Test.cs')
    Write-Host "Running $Suite"
    & $compiler /nologo /langversion:5 /codepage:65001 /optimize+ /warn:4 /warnaserror /target:exe "/out:$program" /r:System.Drawing.dll /r:System.Windows.Forms.dll @Resources @sourcePaths $testPath
    if ($LASTEXITCODE -ne 0) { throw "$Suite failed to compile." }
    & $program
    if ($LASTEXITCODE -ne 0) { throw "$Suite failed with exit code $LASTEXITCODE." }
}

try {
    Push-Location -LiteralPath $stage
    try {
        Invoke-CursorTest -Suite Motion -Modules Motion
        Invoke-CursorTest -Suite Signals -Modules Signals
        $poses = Join-Path $project '..\..\shared\poses.bin'
        Invoke-CursorTest -Suite Art -Modules Motion,Art,PoseLibrary -Resources "/resource:$poses,poses.bin"
        Write-Host 'All three suites passed.'
    }
    finally { Pop-Location }
}
finally {
    # Never clean the project or a caller's working directory. Only this run's
    # fresh, named and marked directory immediately below the system temp root.
    $resolved = (Resolve-Path -LiteralPath $stage).ProviderPath
    $tempItem = Get-Item -LiteralPath $resolved -Force
    if ($resolved -ne $stage -or $tempItem.Parent.FullName -ne $tempRoot.TrimEnd('\') -or
        $tempItem.Name -ne $label -or ($tempItem.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        (Get-Content -LiteralPath $marker -Raw) -ne $label) { throw "Unexpected test directory $resolved" }
    Remove-Item -LiteralPath $resolved -Recurse -Force
}
