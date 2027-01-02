param([string]$Dwg,[string]$Scr,[string]$Log,[int]$TimeoutMin=9)
$acc="C:\Program Files\Autodesk\AutoCAD 2026\accoreconsole.exe"
$p=Start-Process -FilePath $acc -ArgumentList "/i `"$Dwg`" /s `"$Scr`"" -NoNewWindow -PassThru -RedirectStandardOutput $Log
if(-not $p.WaitForExit($TimeoutMin*60000)){ $p.Kill(); "TIMEOUT $Scr" }
$t=[IO.File]::ReadAllText($Log,[Text.Encoding]::Unicode); [IO.File]::WriteAllText($Log,$t,(New-Object Text.UTF8Encoding($true)))
