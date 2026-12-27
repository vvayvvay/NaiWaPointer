param([switch]$RequireHidden)
$ErrorActionPreference = 'Stop'
if (-not ('CursorInkProbe' -as [type])) { Add-Type -Path (Join-Path $PSScriptRoot 'CursorInkProbe.cs') }
$sum=0
foreach($role in 32512,32650,32516,32651,32649,32513,32644){
    $n=[CursorInkProbe]::Check($role)
    if($role -ne 32513 -and $role -ne 32644){$sum+=$n}
    [pscustomobject]@{CursorId=$role; ChangedPixels=$n}
}
if($RequireHidden -and $sum -gt 0){throw "Windows still shows a standard arrow or hand"}
